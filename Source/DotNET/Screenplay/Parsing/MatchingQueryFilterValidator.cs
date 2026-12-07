// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class MatchingQueryFilterValidator
{
    internal static void Validate(
        IEnumerable<ConceptSyntax> concepts,
        IReadOnlyList<(SliceSyntax Slice, DeclarationScope Scope)> slices,
        ConsistencyDeclarations declarations,
        ParserContext context)
    {
        var textTypes = concepts.Where(concept => concept.Type == "String" && !concept.Values.Any())
            .Select(concept => concept.Name).ToHashSet(StringComparer.Ordinal);
        textTypes.Add("String");

        var filters = from entry in slices
                      from query in entry.Slice.Queries
                      from filter in query.Filters
                      where filter.Matching is not null
                      select (entry.Scope, ReturnType: query.ReturnType.Name, Filter: filter);
        foreach (var (scope, returnType, filter) in filters)
        {
            if (!IsText(filter.Type, textTypes))
            {
                context.Error(DiagnosticCodes.MatchingFilterNeedsText, $"Matching filter '{filter.Name}' requires a String or String concept", filter.Location);
                continue;
            }

            var properties = declarations.ViewProperties(returnType, scope);
            foreach (var invalid in InvalidComparisons(filter.Matching!, filter.Name, properties, textTypes))
            {
                context.Error(DiagnosticCodes.MatchingFilterComparisonUnsupported, "Expected a matching condition comparing a read-model text property to the filter argument with 'contains' or 'starts with'", invalid.Location);
            }
        }
    }

    static IEnumerable<ConditionSyntax> InvalidComparisons(ConditionSyntax condition, string argument, IEnumerable<PropertySyntax>? properties, HashSet<string> textTypes)
    {
        if (condition is LogicalConditionSyntax logical)
        {
            return InvalidComparisons(logical.Left, argument, properties, textTypes)
                .Concat(InvalidComparisons(logical.Right, argument, properties, textTypes));
        }

        if (condition is not ComparisonConditionSyntax { LeftExpression: null, Right: PathExpressionSyntax path, Operator: ComparisonOperator.Contains or ComparisonOperator.StartsWith } comparison || path.Path != argument)
        {
            return [condition];
        }

        var isTextProperty = properties is null || properties.Any(property => property.Name == comparison.Left && IsText(property.Type, textTypes));
        return isTextProperty ? [] : [condition];
    }

    static bool IsText(TypeRefSyntax type, HashSet<string> textTypes) => !type.IsCollection && textTypes.Contains(type.Name);
}
