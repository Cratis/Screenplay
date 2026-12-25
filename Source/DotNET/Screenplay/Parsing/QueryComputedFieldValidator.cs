// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class QueryComputedFieldValidator
{
    const string Invalid = DiagnosticCodes.InvalidQueryComputedField;

    internal static void Validate(ApplicationSyntax application, ConsistencyDeclarations declarations, ParserContext context)
    {
        var concepts = application.Concepts.ToLookup(concept => concept.Name, StringComparer.Ordinal);
        foreach (var (slice, scope) in declarations.Slices)
        {
            foreach (var query in slice.Queries.Where(query => query.ComputedFields.Any()))
            {
                var row = declarations.ViewProperties(query.ReturnType.Name, scope)?.ToLookup(property => property.Name, StringComparer.Ordinal);
                new QueryValidation(query, row, concepts, context).Validate();
            }
        }
    }

    internal static PropertySyntax ResultProperty(QueryComputedFieldSyntax field, IEnumerable<PropertySyntax> row)
    {
        var optional = row.Any(property => property.Type.IsOptional &&
            ((field.From != "today" && property.Name == field.From) || (field.To != "today" && property.Name == field.To)));
        return new(field.Field, new TypeRefSyntax("Int", false, optional, field.Location), field.Location);
    }

    internal static bool CheckUse(ParserContext context, IEnumerable<QueryComputedFieldSyntax> fields, ComparisonConditionSyntax comparison, string directive, bool matching = false)
    {
        if (!fields.Any()) return false;
        var paths = comparison.LeftExpression is { } left ? Paths(left) : [comparison.Left];
        if (!matching) paths = paths.Concat(Paths(comparison.Right).Where(path => path is not ("today" or "now")));
        return paths.Any(path => CheckUse(context, fields, path, directive, comparison.Location));
    }

    internal static bool CheckUse(ParserContext context, IEnumerable<QueryComputedFieldSyntax> fields, string path, string directive, SourceLocation location)
    {
        var field = path.Split('.', 2)[0];
        if (!fields.Any(candidate => candidate.Field == field)) return false;
        context.Error(Invalid, $"Computed query field '{field}' cannot be used in '{directive}'", location);
        return true;
    }

    static IEnumerable<string> Paths(ExpressionSyntax expression) => expression switch
    {
        PathExpressionSyntax path => [path.Path],
        ArithmeticExpressionSyntax arithmetic => Paths(arithmetic.Left).Concat(Paths(arithmetic.Right)),
        DateOfExpressionSyntax date => Paths(date.Operand),
        ClockOffsetExpressionSyntax { AmountPath: { } amount } => [amount],
        _ => []
    };

    static bool SupportsComputedFields(QuerySyntax query)
    {
        var keyed = query.By is not null || query.ByParts.Any();
        return query.Performer is null && (query.ReturnType.IsCollection || (keyed && query.ReturnType.IsOptional));
    }

    sealed class QueryValidation(QuerySyntax query, ILookup<string, PropertySyntax>? row, ILookup<string, ConceptSyntax> concepts, ParserContext context)
    {
        public void Validate()
        {
            var names = query.Tones.SelectMany(tone => new[] { tone.Field, tone.ToneField }).ToHashSet(StringComparer.Ordinal);
            foreach (var field in query.ComputedFields)
            {
                if (!SupportsComputedFields(query))
                {
                    context.Error(Invalid, QueryComputedFieldParser.QueryShape, field.Location);
                    continue;
                }

                if (!names.Add(field.Field) || row?.Contains(field.Field) == true)
                    context.Error(Invalid, $"Computed query field '{field.Field}' conflicts with a read model field, tone or another computed field", field.Location);

                if (string.Equals(field.From, "today", StringComparison.Ordinal) && string.Equals(field.To, "today", StringComparison.Ordinal))
                    context.Error(Invalid, "A computed query field needs at least one Date field; both operands cannot be 'today'", field.Location);

                ValidateOperand(field, field.From);
                if (field.To != field.From) ValidateOperand(field, field.To);
            }
        }

        void ValidateOperand(QueryComputedFieldSyntax field, string operand)
        {
            if (operand == "today") return;
            if (CheckUse(context, query.ComputedFields, operand, "compute", field.Location)) return;
            if (row is null) return;

            var type = row[operand].FirstOrDefault()?.Type;
            var primitive = PrimitiveOf(type);
            if (primitive == "DateTime")
                context.Error(Invalid, $"Computed query field '{field.Field}' cannot use DateTime operand '{operand}'; use Date fields", field.Location);
            else if (primitive != "Date" || type?.IsCollection != false)
                context.Error(Invalid, $"Computed query field '{field.Field}' needs a scalar Date field or 'today', not '{operand}'", field.Location);
        }

        string? PrimitiveOf(TypeRefSyntax? type) => type is null ? null : concepts[type.Name].FirstOrDefault()?.Type ?? type.Name;
    }
}
