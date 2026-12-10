// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        static bool ReplacesReadModelField(SemanticQueryTone tone, SemanticReadModel readModel) =>
            readModel.Properties.Any(property => property.Name == tone.Field || property.Name == tone.ToneField);

        static bool IsToneField(string name) => !string.IsNullOrEmpty(name) &&
            (name[0] == '_' || char.IsAsciiLetterLower(name[0])) && name.All(character => char.IsLetterOrDigit(character) || character == '_');

        static void ValidateOutcome(SemanticQueryToneOutcome outcome, Dictionary<string, string> labels)
        {
            if (outcome.Tone is not ("success" or "warning" or "danger") || string.IsNullOrWhiteSpace(outcome.Label))
                throw new InvalidSemanticContract("A query tone outcome needs visible status words and a tone of success, warning or danger.");
            if (labels.TryGetValue(outcome.Label, out var previous) && previous != outcome.Tone)
                throw new InvalidSemanticContract("A query tone label cannot represent different tones.");
            labels[outcome.Label] = outcome.Tone;
        }

        static bool IsRowComparison(SemanticComparison comparison, Dictionary<SemanticId, SemanticProperty> properties) =>
            comparison.Left is { Property.IsSet: true, Value: null, Clock: null, DateOf: false, Read: null, CallerId: false } &&
            properties.TryGetValue(comparison.Left.Property, out var property) && !property.Type.IsCollection &&
            comparison.Right is { Property.IsSet: false, DateOf: false, Read: null, CallerId: false } &&
            Enum.IsDefined(comparison.Operator) && comparison.Operator is not (SemanticComparisonOperator.Contains or SemanticComparisonOperator.StartsWith);

        void ValidateQueryTone(SemanticKeyedQuery query, SemanticReadModel readModel)
        {
            if (query.Tones is not { } tone) return;
            if (!_semanticVersion.IsAtLeast(SemanticVersion.V63)) throw new InvalidSemanticContract("Query tones require ESM v63 or later.");
            if (tone.Cases.IsDefaultOrEmpty || !IsToneField(tone.Field) || ReplacesReadModelField(tone, readModel))
            {
                throw new InvalidSemanticContract("A query tone needs cases and two distinct result fields that do not replace any read model field.");
            }

            var labels = new Dictionary<string, string>(StringComparer.Ordinal);
            var properties = readModel.Properties.ToDictionary(property => property.Id, property => property with { Type = property.Type with { IsOptional = false } });
            foreach (var @case in tone.Cases)
            {
                ValidateOutcome(@case.Outcome, labels);
                ValidateToneCondition(@case.Condition, properties, 0);
            }
            if (tone.Otherwise is { } fallback) ValidateOutcome(fallback, labels);
        }

        void ValidateToneCondition(SemanticCondition condition, Dictionary<SemanticId, SemanticProperty> properties, int depth)
        {
            if (depth > 32) throw new InvalidSemanticContract("Condition nesting exceeds the portable limit of 32.");
            if (condition is SemanticLogicalCondition logical && Enum.IsDefined(logical.Operator))
            {
                ValidateToneCondition(logical.Left, properties, depth + 1);
                ValidateToneCondition(logical.Right, properties, depth + 1);
                return;
            }

            if (condition is not SemanticComparison comparison || !IsRowComparison(comparison, properties))
            {
                throw new InvalidSemanticContract("A query tone condition must compare a scalar row property to a literal or today.");
            }
            ValidateToneComparison(comparison, properties);
        }

        void ValidateToneComparison(SemanticComparison comparison, Dictionary<SemanticId, SemanticProperty> properties)
        {
            if (comparison.Right.Clock is { } clock)
            {
                if (clock is not { Kind: SemanticClockKind.Today, Unit: SemanticClockUnit.Day, DateOf: false, AmountFrom: null })
                    throw new InvalidSemanticContract("A query tone clock operand must be today, with a whole day offset.");
            }
            else if (comparison.Right.Value is SemanticNullValue && comparison.Operator == SemanticComparisonOperator.Equal)
            {
                return;
            }
            ValidateComparison(comparison, properties, allowCommandComparisons: true);
        }
    }
}
