// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class QueryRowFilterValidator
{
    internal const string UnsupportedOperands = "Query filters admit literals, 'today' with whole days and 'now' with whole days, hours or minutes; date of, value offsets and arithmetic are not admitted (#1229)";

    const string InvalidFilter = DiagnosticCodes.InvalidQueryRowFilter;

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        var concepts = application.Concepts.ToLookup(concept => concept.Name, StringComparer.Ordinal);
        foreach (var (slice, scope) in declarations.Slices)
        {
            foreach (var query in slice.Queries.Where(query => query.RowFilters.Any()))
            {
                ValidateQuery(query, declarations.ViewProperties(query.ReturnType.Name, scope), concepts, context);
            }
        }
    }

    internal static string? ClockName(ExpressionSyntax expression) => expression switch
    {
        PathExpressionSyntax { Path: "today" or "now" } path => path.Path,
        ClockOffsetExpressionSyntax offset => offset.Clock,
        _ => null
    };

    static bool IsUnkeyedCollection(QuerySyntax query) =>
        query.ReturnType.IsCollection && query.By is null && !query.ByParts.Any() && query.Performer is null;

    static void ValidateQuery(QuerySyntax query, IEnumerable<PropertySyntax>? row, ILookup<string, ConceptSyntax> concepts, ParserContext context)
    {
        if (!IsUnkeyedCollection(query))
        {
            context.Error(InvalidFilter, "Fixed query filters require an unkeyed declarative read-model collection query", query.RowFilters.First().Location);
            return;
        }

        if (row is null) return;
        var properties = row.ToLookup(property => property.Name, StringComparer.Ordinal);
        foreach (var comparison in query.RowFilters.SelectMany(filter => QueryToneValidator.Comparisons(filter.Condition)))
        {
            var type = properties[comparison.Left].FirstOrDefault()?.Type;
            if (CheckComparison(comparison, type, concepts) is { } diagnostic)
                context.Error(diagnostic.Code, diagnostic.Message, comparison.Location);
        }
    }

    static (string Code, string Message)? CheckComparison(ComparisonConditionSyntax comparison, TypeRefSyntax? type, ILookup<string, ConceptSyntax> concepts)
    {
        var right = comparison.Right;
        if (comparison.LeftExpression is not null || UnsupportedOperand(right))
            return (DiagnosticCodes.UnsupportedSemanticSyntax, UnsupportedOperands);
        if (type is not { IsCollection: false })
            return (InvalidFilter, $"Query filter condition requires a scalar row field, not '{comparison.Left}'");

        var clock = ClockName(right);
        if (comparison.Operator is ComparisonOperator.Contains or ComparisonOperator.StartsWith || (clock is null && right is not LiteralExpressionSyntax))
            return (InvalidFilter, "Query filter condition expects a row field compared with a literal, 'today' or 'now' using ==, !=, <, <=, > or >=");
        if (clock is not null)
            return CheckClock(clock, comparison.Left, concepts[type.Name].FirstOrDefault()?.Type ?? type.Name);
        return CheckLiteral(right, comparison.Operator);
    }

    static bool UnsupportedOperand(ExpressionSyntax right) => right switch
    {
        DateOfExpressionSyntax or ClockOffsetExpressionSyntax { AmountPath: not null } => true,
        ClockOffsetExpressionSyntax offset when string.Equals(offset.Clock, "today", StringComparison.Ordinal) => offset.Unit is not ("day" or "days"),
        _ => false
    };

    static (string Code, string Message)? CheckClock(string clock, string field, string primitive) => (clock, primitive) switch
    {
        ("today", "DateTime") => (DiagnosticCodes.UnsupportedSemanticSyntax, "Query filters cannot compare a DateTime field with 'today'; use 'now - N days' instead (#1229)"),
        ("today", not "Date") => (InvalidFilter, $"Query filter comparison with 'today' requires a Date field, not '{field}'"),
        ("now", not "DateTime") => (InvalidFilter, $"Query filter comparison with 'now' requires a DateTime field, not '{field}'"),
        _ => null
    };

    static (string Code, string Message)? CheckLiteral(ExpressionSyntax right, ComparisonOperator comparison) => right switch
    {
        LiteralExpressionSyntax { Value: double number } when !double.IsFinite(number) || Math.Abs(number) >= (double)decimal.MaxValue =>
            (InvalidFilter, "Query filter numeric literal is outside the portable Decimal range"),
        LiteralExpressionSyntax { Value: null } when comparison != ComparisonOperator.Equal => (InvalidFilter, "A query filter can only test null with '=='"),
        _ => null
    };
}
