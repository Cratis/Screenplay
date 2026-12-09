// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        ImmutableArray<SemanticCompositeType> _boundTypes = [];
        Dictionary<SemanticId, SemanticCompositeType> _queryFilterTypes = [];

        static string? QueryFilterRefusal(QuerySyntax query, QueryParameterSyntax filter, SemanticTypeReference type, SemanticProperty? property, HashSet<string> names)
        {
            if (!query.ReturnType.IsCollection) return "requires a read-model collection.";
            if (filter.Source is not null) return "uses 'from', which is not admitted into the executable model.";
            if (!names.Add(filter.Name)) return "has a repeated name.";
            if (filter.Name == query.By?.Name) return "duplicates the 'by' argument name.";
            if (filter.Matching is not null) return null;
            if (property is null) return "has no same-named read-model property.";
            if (property.Type.IsCollection || type.IsCollection || property.Type.Kind is not (SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept)) return "requires a primitive, concept or enum scalar property.";
            if (type.Kind != property.Type.Kind || type.Primitive != property.Type.Primitive || type.Target != property.Type.Target) return "must have the same type as its read-model property, ignoring optionality.";

            return null;
        }

        static bool IsMembership(BoundReadModel model, string path) => MatchingQueryFilterValidator.IsMembership(
            path,
            name => model.Properties.TryGetValue(name, out var property) && property.Type.IsCollection);

        static bool IsScalarFilterType(SemanticTypeReference type) => !type.IsCollection && type.Kind is SemanticTypeReferenceKind.Primitive or SemanticTypeReferenceKind.Concept;

        static bool SameFilterType(SemanticTypeReference left, SemanticTypeReference right) => left with { IsOptional = false } == right with { IsOptional = false };

        ImmutableArray<SemanticQueryFilter> BindQueryFilters(SemanticAddress address, QuerySyntax query, BoundReadModel readModel)
        {
            var filters = ImmutableArray.CreateBuilder<SemanticQueryFilter>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var filter in query.Filters)
            {
                var type = BindTypeReference(filter.Type);
                readModel.Properties.TryGetValue(filter.Name, out var property);
                var reason = QueryFilterRefusal(query, filter, type, property, names);
                if (reason is not null)
                {
                    if (reason == "has no same-named read-model property." && SuggestMembership(filter.Name, type, readModel) is { } path)
                        Error(DiagnosticCodes.QueryFilterTargetsChildCollection, MatchingQueryFilterValidator.MissingProperty(query.Name, filter.Name, path), filter.Location);
                    else
                        Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Query '{query.Name}' filter '{filter.Name}' {reason}", filter.Location);
                    continue;
                }

                var id = Resolve(SemanticAddress.ForQueryArgument(address, filter.Name), filter.Location);
                if (filter.Matching is not { } matching)
                {
                    filters.Add(new(id, filter.Name, type, property!.Id));
                }
                else if (BindMatchingFilter(filter.Name, id, type, readModel, matching) is { } bound)
                {
                    filters.Add(bound);
                }
            }

            return filters.ToImmutable();
        }

        string? SuggestMembership(string name, SemanticTypeReference type, BoundReadModel model)
        {
            if (!IsScalarFilterType(type)) return null;
            var collections = model.Properties.Values.Where(property => property.Type is { IsCollection: true, IsOptional: false }).ToArray();
            return collections.FirstOrDefault(property => MemberOf(property, name) is { } member && SameFilterType(type, member.Type)) is { } composite
                ? $"{composite.Name}.{name}"
                : collections.FirstOrDefault(property => SameFilterType(type, property.Type with { IsCollection = false }))?.Name;
        }

        bool RefuseOpaqueMatchingFilters(IEnumerable<QueryParameterSyntax> filters, string query, string kind)
        {
            var matching = filters.Where(filter => filter.Matching is not null).ToArray();
            foreach (var filter in matching)
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Matching filter '{filter.Name}' of {kind} query '{query}' is not admitted into the executable model.", filter.Location);
            return matching.Length > 0;
        }

        SemanticQueryFilter? BindMatchingFilter(string name, SemanticId id, SemanticTypeReference type, BoundReadModel readModel, ConditionSyntax matching)
        {
            if (MatchingQueryFilterValidator.Comparisons(matching).Any(comparison => !IsMembership(readModel, comparison.Left)) && !IsMatchingText(name, type))
            {
                Error(DiagnosticCodes.MatchingFilterNeedsText, $"Matching filter '{name}' requires a String or String concept", matching.Location);
                return null;
            }

            return BindFilterMatch(name, id, type, readModel, matching) is { } match ? new(id, name, type, default) { Match = match } : null;
        }

        SemanticCondition? BindFilterMatch(string name, SemanticId id, SemanticTypeReference type, BoundReadModel readModel, ConditionSyntax condition)
        {
            if (condition is LogicalConditionSyntax logical)
            {
                var left = BindFilterMatch(name, id, type, readModel, logical.Left);
                var right = BindFilterMatch(name, id, type, readModel, logical.Right);
                return left is not null && right is not null
                    ? new SemanticLogicalCondition(left, logical.Operator == LogicalOperator.And ? SemanticLogicalOperator.And : SemanticLogicalOperator.Or, right)
                    : null;
            }

            if (condition is ComparisonConditionSyntax comparison)
            {
                if (IsMembership(readModel, comparison.Left))
                {
                    var membership = BindMembershipComparison(name, id, type, readModel, comparison);
                    if (membership is null) Error(DiagnosticCodes.MatchingFilterMembershipUnsupported, MatchingQueryFilterValidator.InvalidMembership, condition.Location);
                    return membership;
                }

                if (BindTextComparison(name, id, readModel, comparison) is { } match) return match;
            }

            Error(DiagnosticCodes.MatchingFilterComparisonUnsupported, "Expected a matching condition comparing a read-model text property to the filter argument with 'contains' or 'starts with'", condition.Location);
            return null;
        }

        SemanticComparison? BindMembershipComparison(string name, SemanticId id, SemanticTypeReference type, BoundReadModel model, ComparisonConditionSyntax comparison)
        {
            if (comparison is not { Operator: ComparisonOperator.Contains, LeftExpression: null, Right: PathExpressionSyntax argument } || argument.Path != name || !IsScalarFilterType(type)) return null;
            var path = comparison.Left.Split('.');
            if (path.Length > 2 || !model.Properties.TryGetValue(path[0], out var property) || property.Type is not { IsCollection: true, IsOptional: false }) return null;
            var member = path.Length == 2 ? MemberOf(property, path[1]) : null;
            var matchedType = path.Length == 2 ? member?.Type : property.Type with { IsCollection = false };
            if (matchedType is null || !SameFilterType(type, matchedType)) return null;

            return new(new(property.Id, null) { Member = member?.Id }, SemanticComparisonOperator.Contains, new(id, null));
        }

        SemanticProperty? MemberOf(SemanticProperty collection, string member) => _queryFilterTypes.TryGetValue(collection.Type.Target, out var type)
            ? type.Properties.FirstOrDefault(property => property.Name == member)
            : null;

        SemanticComparison? BindTextComparison(string name, SemanticId id, BoundReadModel readModel, ComparisonConditionSyntax comparison)
        {
            if (comparison is not { LeftExpression: null, Right: PathExpressionSyntax argument, Operator: ComparisonOperator.Contains or ComparisonOperator.StartsWith } || argument.Path != name) return null;
            if (!readModel.Properties.TryGetValue(comparison.Left, out var property) || !IsMatchingText(property.Name, property.Type)) return null;

            var op = comparison.Operator == ComparisonOperator.Contains ? SemanticComparisonOperator.Contains : SemanticComparisonOperator.StartsWith;
            return new(new(property.Id, null), op, new(id, null));
        }

        bool IsMatchingText(string name, SemanticTypeReference type)
        {
            var subject = CommandValidationSubject(name, type);
            return !subject.IsCollection && subject.Primitive == SemanticPrimitiveType.Text && subject.Values.IsDefaultOrEmpty;
        }
    }
}
