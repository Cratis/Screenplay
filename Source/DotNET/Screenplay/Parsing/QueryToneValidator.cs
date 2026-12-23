// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Indexing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class QueryToneValidator
{
    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        var concepts = application.Concepts.ToLookup(concept => concept.Name, StringComparer.Ordinal);
        foreach (var (slice, scope) in declarations.Slices)
        {
            foreach (var query in slice.Queries.Where(query => query.Tones.Any()))
            {
                ValidateQuery(query, declarations.ViewProperties(query.ReturnType.Name, scope), concepts, declarations.IsPrimitive(PrimitiveNames.Time), context);
            }
        }
    }

    internal static IEnumerable<PropertySyntax>? ResultProperties(ScreenDataSyntax data, DeclarationScope scope, ConsistencyDeclarations declarations)
    {
        var row = declarations.ViewProperties(data.Type.Name, scope);
        if (row is null) return null;
        var query = declarations.Resolve(data.Query, scope, slice => slice.Queries, query => query.Name)?.Node;
        return query?.Tones.SingleOrDefault() is { } tone && query.ReturnType.Name == data.Type.Name ? row.Concat(Fields(tone)) : row;
    }

    internal static IEnumerable<PropertySyntax> Fields(QueryToneSyntax tone)
    {
        var type = new TypeRefSyntax("String", false, tone.Otherwise is null, tone.Location);
        return [new(tone.Field, type, tone.Location), new(tone.ToneField, type, tone.Location)];
    }

    internal static bool IsToday(ExpressionSyntax expression) => expression switch
    {
        PathExpressionSyntax path => path.Path == "today",
        ClockOffsetExpressionSyntax { AmountPath: null } offset => offset.Clock == "today" && (offset.Unit == "day" || offset.Unit == "days"),
        _ => false
    };

    internal static void RequireStatusColumn(ScreenTableSyntax table, string status, ParserContext context, Func<string, string>? path = null)
    {
        if (!table.Columns.Any(column => (path?.Invoke(column.Property) ?? column.Property) == status))
            context.Warning(DiagnosticCodes.TonedTableWithoutStatusColumn, $"Table '{table.Target}' must show 'column {status}' so its row tint is not the only cue", table.Location);
    }

    internal static IEnumerable<ComparisonConditionSyntax> Comparisons(ConditionSyntax? condition) => condition switch
    {
        LogicalConditionSyntax logical => Comparisons(logical.Left).Concat(Comparisons(logical.Right)),
        ComparisonConditionSyntax comparison => [comparison],
        _ => []
    };

    // A composite type or import named 'Time' is not the primitive, so it names no primitive here.
    internal static string? Primitive(string type, ILookup<string, ConceptSyntax> concepts, bool timeIsPrimitive) =>
        concepts[type].FirstOrDefault()?.Type ?? (type == PrimitiveNames.Time && !timeIsPrimitive ? null : type);

    static void ValidateQuery(QuerySyntax query, IEnumerable<PropertySyntax>? row, ILookup<string, ConceptSyntax> concepts, bool timeIsPrimitive, ParserContext context)
    {
        var tone = query.Tones.Single();
        if (query.Performer is not null)
        {
            context.Error(DiagnosticCodes.InvalidQueryTone, "A query tone needs a declarative read-model query", tone.Location);
            return;
        }

        if (row is null) return;
        var properties = row.ToLookup(property => property.Name, StringComparer.Ordinal);
        if (properties.Contains(tone.Field) || properties.Contains(tone.ToneField))
        {
            context.Error(DiagnosticCodes.InvalidQueryTone, $"Tone '{tone.Field}' and its companion '{tone.ToneField}' cannot replace read model fields", tone.Location);
        }

        foreach (var comparison in tone.Cases.SelectMany(@case => Comparisons(@case.Condition)))
        {
            if (QueryComputedFieldValidator.CheckUse(context, query.ComputedFields, comparison, "tone")) continue;
            var type = properties[comparison.Left].FirstOrDefault()?.Type;
            CheckComparison(comparison, type, type is null ? null : Primitive(type.Name, concepts, timeIsPrimitive), context);
        }
    }

    static void CheckComparison(ComparisonConditionSyntax comparison, TypeRefSyntax? type, string? primitive, ParserContext context)
    {
        if (ValidateComparison(comparison, type, primitive, context) is { } message)
            context.Error(DiagnosticCodes.InvalidQueryTone, message, comparison.Location);
    }

    static string? ValidateComparison(ComparisonConditionSyntax comparison, TypeRefSyntax? type, string? primitive, ParserContext context)
    {
        var right = comparison.Right;
        var today = IsToday(right);
        if (UsesRefusedClock(comparison, today, type, primitive))
        {
            context.Error(DiagnosticCodes.UnsupportedSemanticSyntax, "Query tone cases admit only a Date field compared with 'today' or 'today' offset in days; other clock forms are not admitted (#1229)", comparison.Location);
            return null;
        }
        if (type?.IsCollection != false)
            return $"Query tone condition requires a scalar row field, not '{comparison.Left}'";
        if (!SupportsComparison(comparison, today))
            return "Query tone condition expects a row field compared with a literal or 'today' using ==, !=, <, <=, > or >=";
        if (today && primitive != "Date")
            return $"Query tone comparison with 'today' requires a Date field, not '{comparison.Left}'";
        if (primitive == PrimitiveNames.Time && right is LiteralExpressionSyntax { Value: not null } literal && !LiteralKinds.Fits(literal.Value, primitive))
            return "A query tone compares a Time field with a time of day, 'HH:mm' to 'HH:mm:ss.fffffff'";
        if (right is LiteralExpressionSyntax { Value: null } && comparison.Operator != ComparisonOperator.Equal)
            return "A query tone can only test null with '=='";
        return null;
    }

    static bool SupportsComparison(ComparisonConditionSyntax comparison, bool today) =>
        (today || comparison.Right is LiteralExpressionSyntax) && comparison.Operator is not (ComparisonOperator.Contains or ComparisonOperator.StartsWith);

    static bool UsesRefusedClock(ComparisonConditionSyntax comparison, bool today, TypeRefSyntax? type, string? primitive)
    {
        if (comparison.LeftExpression is not null) return true;
        if (type is null && (comparison.Left == "today" || comparison.Left == "now")) return true;
        return comparison.Right switch
        {
            DateOfExpressionSyntax => true,
            PathExpressionSyntax path => path.Path == "now" || (today && primitive == "DateTime"),
            ClockOffsetExpressionSyntax => !today || primitive == "DateTime",
            _ => false
        };
    }
}
