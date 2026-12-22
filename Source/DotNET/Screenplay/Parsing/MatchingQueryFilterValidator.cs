// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class MatchingQueryFilterValidator
{
    internal const string InvalidMembership = "Expected collection membership: use '<collection>[.<member>] contains <filter>' with a non-optional collection and a scalar element or member of the filter type";

    internal static void Validate(
        IEnumerable<ConceptSyntax> concepts,
        IReadOnlyList<(SliceSyntax Slice, DeclarationScope Scope)> slices,
        ConsistencyDeclarations declarations,
        ParserContext context)
    {
        var textTypes = concepts.Where(concept => concept.Type == "String" && !concept.Values.Any())
            .Select(concept => concept.Name).ToHashSet(StringComparer.Ordinal);
        textTypes.Add("String");

        foreach (var (slice, scope) in slices)
        {
            foreach (var query in slice.Queries.Where(query => query.Filters.Any()))
            {
                var properties = declarations.ViewProperties(query.ReturnType.Name, scope)?.ToArray();
                new FilterValidation(query, properties, textTypes, declarations).Validate(context);
            }
        }
    }

    internal static string MissingProperty(string query, string filter, string path) =>
        $"Query '{query}' filter '{filter}' has no same-named read-model property; '{Root(path)}' is a collection: write 'matching {path} contains {filter}'";

    internal static string? Suggestion(QueryParameterSyntax filter, IEnumerable<PropertySyntax> properties, Func<string, IEnumerable<PropertySyntax>?> members, Func<string, bool> isScalar)
    {
        if (filter.Type.IsCollection || !isScalar(filter.Type.Name)) return null;
        var collections = properties.Where(property => property.Type is { IsCollection: true, IsOptional: false }).ToArray();
        foreach (var collection in collections)
        {
            if (members(collection.Type.Name)?.Any(member => member.Name == filter.Name && !member.Type.IsCollection && member.Type.Name == filter.Type.Name) == true)
                return $"{collection.Name}.{filter.Name}";
        }

        return collections.FirstOrDefault(property => property.Type.Name == filter.Type.Name)?.Name;
    }

    internal static IEnumerable<ComparisonConditionSyntax> Comparisons(ConditionSyntax condition) => condition switch
    {
        LogicalConditionSyntax logical => Comparisons(logical.Left).Concat(Comparisons(logical.Right)),
        ComparisonConditionSyntax comparison => [comparison],
        _ => []
    };

    internal static string Root(string path) => path.Split('.', 2)[0];

    internal static bool IsMembership(string path, Func<string, bool> isCollection) => path.Contains('.') || isCollection(path);

    internal static string SearchRequiresText(string query, string parameter) =>
        $"Search sets '{query}.{parameter}', but query '{query}' requires a text matching filter for '{parameter}'";

    static bool MatchesMember(TypeRefSyntax filter, string path, PropertySyntax? property, ConsistencyDeclarations declarations)
    {
        if (filter.IsCollection || !declarations.IsScalar(filter.Name) || property?.Type is not { IsCollection: true, IsOptional: false } type) return false;
        return path.Split('.') switch
        {
            [_] => type.Name == filter.Name,
            [_, var field] => declarations.TypeProperties(type.Name)?.Any(member => member.Name == field && !member.Type.IsCollection && member.Type.Name == filter.Name) == true,
            _ => false
        };
    }

    sealed class FilterValidation(QuerySyntax query, PropertySyntax[]? properties, HashSet<string> textTypes, ConsistencyDeclarations declarations)
    {
        internal void Validate(ParserContext context)
        {
            foreach (var filter in query.Filters)
            {
                if (filter.Matching is { } match)
                {
                    if (!Comparisons(match).Any(comparison => QueryComputedFieldValidator.CheckUse(context, query.ComputedFields, comparison, "filter", matching: true)))
                    {
                        ValidateMatch(filter, match, context);
                    }
                }
                else if (!QueryComputedFieldValidator.CheckUse(context, query.ComputedFields, filter.Name, "filter", filter.Location) && SuggestBareFilter(filter) is { } suggestion)
                {
                    context.Error(DiagnosticCodes.QueryFilterTargetsChildCollection, MissingProperty(query.Name, filter.Name, suggestion), filter.Location);
                }
            }
        }

        string? SuggestBareFilter(QueryParameterSyntax filter)
        {
            if (query is not { Performer: null, ReturnType.IsCollection: true } || filter.Source is not null || query.By?.Name == filter.Name) return null;
            return properties is not null && Find(filter.Name) is null
                ? Suggestion(filter, properties, declarations.TypeProperties, declarations.IsScalar)
                : null;
        }

        void ValidateMatch(QueryParameterSyntax filter, ConditionSyntax condition, ParserContext context)
        {
            var comparisons = Comparisons(condition).ToArray();
            if (!IsText(filter.Type) && (comparisons.Length == 0 || comparisons.Any(comparison => !IsMembership(comparison))))
            {
                context.Error(DiagnosticCodes.MatchingFilterNeedsText, $"Matching filter '{filter.Name}' requires a String or String concept", filter.Location);
                return;
            }

            foreach (var comparison in comparisons) ValidateComparison(filter, comparison, context);
        }

        void ValidateComparison(QueryParameterSyntax filter, ComparisonConditionSyntax comparison, ParserContext context)
        {
            var targetsArgument = comparison is { LeftExpression: null, Right: PathExpressionSyntax path } && path.Path == filter.Name;
            if (IsMembership(comparison))
            {
                if (!targetsArgument || comparison.Operator != ComparisonOperator.Contains || !IsValidMembership(filter.Type, comparison.Left))
                    context.Error(DiagnosticCodes.MatchingFilterMembershipUnsupported, InvalidMembership, comparison.Location);
            }
            else if (!targetsArgument || !IsValidTextComparison(comparison))
            {
                context.Error(DiagnosticCodes.MatchingFilterComparisonUnsupported, "Expected a matching condition comparing a read-model text property to the filter argument with 'contains' or 'starts with'", comparison.Location);
            }
        }

        bool IsValidMembership(TypeRefSyntax filter, string path) => properties is null || MatchesMember(filter, path, Find(Root(path)), declarations);

        bool IsValidTextComparison(ComparisonConditionSyntax comparison) => comparison.Operator is ComparisonOperator.Contains or ComparisonOperator.StartsWith &&
            (properties is null || (Find(comparison.Left) is { } property && IsText(property.Type)));

        bool IsMembership(ComparisonConditionSyntax comparison) => MatchingQueryFilterValidator.IsMembership(comparison.Left, name => Find(name)?.Type.IsCollection == true);

        bool IsText(TypeRefSyntax type) => !type.IsCollection && textTypes.Contains(type.Name);

        PropertySyntax? Find(string name) => properties?.FirstOrDefault(property => property.Name == name);
    }
}
