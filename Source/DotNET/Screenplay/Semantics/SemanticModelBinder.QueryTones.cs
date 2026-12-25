// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static SemanticQueryToneOutcome ToneOutcome(QueryToneCaseSyntax @case) => new(@case.Tone.ToString().ToLowerInvariant(), @case.Label);

        SemanticQueryTone? BindQueryTone(QuerySyntax query, BoundReadModel readModel)
        {
            if (query.Tones.SingleOrDefault() is not { } tone) return null;
            var cases = tone.Cases.Select(@case => BindToneCondition(@case.Condition!, readModel.Properties) is { } condition
                ? new SemanticQueryToneCase(ToneOutcome(@case), condition)
                : null).OfType<SemanticQueryToneCase>();
            return new(tone.Field, [.. cases], tone.Otherwise is { } fallback ? ToneOutcome(fallback) : null);
        }

        SemanticCondition? BindToneCondition(ConditionSyntax condition, Dictionary<string, SemanticProperty> row, bool fixedFilter = false)
        {
            if (condition is LogicalConditionSyntax logical)
            {
                var first = BindToneCondition(logical.Left, row, fixedFilter);
                var second = BindToneCondition(logical.Right, row, fixedFilter);
                return first is null || second is null ? null : new SemanticLogicalCondition(
                    first,
                    logical.Operator == LogicalOperator.And ? SemanticLogicalOperator.And : SemanticLogicalOperator.Or,
                    second);
            }

            if (condition is not ComparisonConditionSyntax comparison)
            {
                if (fixedFilter) Error(DiagnosticCodes.InvalidQueryRowFilter, "Query filter condition requires a scalar row comparison", condition.Location);
                return null;
            }

            row.TryGetValue(comparison.Left, out var property);
            if (fixedFilter && !ValidateRowFilterComparison(comparison, property)) return null;
            if (property is null) return null;

            // Command comparisons assume required operands. Query tones check for null before using the same comparator.
            var scalar = new Dictionary<string, SemanticProperty>(StringComparer.Ordinal)
            {
                [property.Name] = property with { Type = property.Type with { IsOptional = false } }
            };
            var clock = QueryRowFilterValidator.ClockName(comparison.Right);
            if (!fixedFilter && !QueryToneValidator.IsToday(comparison.Right)) clock = null;
            if (clock is not null)
            {
                var offset = comparison.Right as ClockOffsetExpressionSyntax ?? new ClockOffsetExpressionSyntax(clock, 0, "day", comparison.Right.Location);
                return BindClockCondition(comparison with { Right = offset }, scalar, fixedFilter ? "query filter" : "query tone");
            }

            if (comparison.Right is not LiteralExpressionSyntax literal) return null;
            var value = BindLiteral(literal);
            if (value is not SemanticNullValue)
            {
                // A row compares a Time field with a literal; its Date and DateTime literals stay refused as before.
                return IsTimeRowComparison(comparison, property)
                    ? BindTimeRowComparison(comparison, property, literal)
                    : BindCondition(comparison, scalar);
            }

            if (comparison.Operator != ComparisonOperator.Equal)
            {
                Error(DiagnosticCodes.InvalidQueryTone, "A query tone can only test null with '=='", comparison.Location);
                return null;
            }
            return new SemanticComparison(new(property.Id, null), SemanticComparisonOperator.Equal, new(default, value));
        }

        bool IsTimeRowComparison(ComparisonConditionSyntax comparison, SemanticProperty property) =>
            !property.Type.IsCollection && comparison.Operator is not (ComparisonOperator.Contains or ComparisonOperator.StartsWith) &&
            CommandValidationSubject(property.Name, property.Type).Primitive == SemanticPrimitiveType.Time;

        SemanticComparison? BindTimeRowComparison(ComparisonConditionSyntax comparison, SemanticProperty property, LiteralExpressionSyntax literal) =>
            BindDateLiteral(literal, SemanticPrimitiveType.Time) is { } time
                ? new SemanticComparison(new(property.Id, null), ConditionOperator(comparison.Operator), new(default, time))
                : null;
    }
}
