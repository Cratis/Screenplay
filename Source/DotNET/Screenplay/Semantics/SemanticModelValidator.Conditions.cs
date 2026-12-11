// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        static bool IsNumber(SemanticPrimitiveType primitive) => primitive is SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber;

        static bool IsScalarPair(SemanticTypeReference left, SemanticTypeReference right, SemanticPrimitiveType leftPrimitive, SemanticPrimitiveType rightPrimitive) =>
            !left.IsCollection && !right.IsCollection && !left.IsOptional && !right.IsOptional &&
            (leftPrimitive == rightPrimitive || (IsNumber(leftPrimitive) && IsNumber(rightPrimitive)));

        static bool SupportsOperator(SemanticComparisonOperator comparisonOperator, SemanticPrimitiveType primitive) =>
            IsNumber(primitive) ||
            (primitive is SemanticPrimitiveType.Text or SemanticPrimitiveType.Boolean && comparisonOperator is SemanticComparisonOperator.Equal or SemanticComparisonOperator.NotEqual);

        void ValidateCondition(SemanticCondition condition, Dictionary<SemanticId, SemanticProperty> properties, int depth = 0, bool allowCommandComparisons = false, bool allowArithmeticReads = false)
        {
            if (depth > 32) throw new InvalidSemanticContract("Condition nesting exceeds the portable limit of 32.");
            switch (condition)
            {
                case SemanticLogicalCondition logical:
                    if (!Enum.IsDefined(logical.Operator)) throw new InvalidSemanticContract("Unknown logical condition operator.");
                    ValidateCondition(logical.Left, properties, depth + 1, allowCommandComparisons, allowArithmeticReads);
                    ValidateCondition(logical.Right, properties, depth + 1, allowCommandComparisons, allowArithmeticReads);
                    break;
                case SemanticComparison comparison:
                    ValidateComparison(comparison, properties, allowCommandComparisons, allowArithmeticReads);
                    break;
                default: throw new InvalidSemanticContract("Unknown condition node.");
            }
        }

        void ValidateComparison(SemanticComparison comparison, Dictionary<SemanticId, SemanticProperty> properties, bool allowCommandComparisons, bool allowArithmeticReads = false)
        {
            if (!comparison.Left.Arithmetic.IsDefault || !comparison.Right.Arithmetic.IsDefault)
            {
                ValidateArithmeticComparison(comparison, properties, allowCommandComparisons, allowArithmeticReads);
                return;
            }
            if (SemanticClockComparison.Uses(comparison))
            {
                ValidateClockCondition(comparison, properties, allowCommandComparisons);
                return;
            }
            if (!Enum.IsDefined(comparison.Operator)) throw new InvalidSemanticContract("Unknown comparison operator.");
            var left = ConditionOperandType(comparison.Left, properties);
            var right = ConditionOperandType(comparison.Right, properties);
            var leftPrimitive = UnderlyingPrimitive(left);
            if (SemanticDateComparison.IsDate(leftPrimitive) && _semanticVersion.IsAtLeast(SemanticVersion.V26))
            {
                ValidateDateCondition(comparison, left, right, leftPrimitive, allowCommandComparisons);
                return;
            }
            if (leftPrimitive == SemanticPrimitiveType.Uuid && _semanticVersion.IsAtLeast(SemanticVersion.V28))
            {
                ValidateUuidCondition(comparison, left, right, allowCommandComparisons);
                return;
            }
            if (!IsScalarPair(left, right, leftPrimitive, UnderlyingPrimitive(right)) || !SupportsOperator(comparison.Operator, leftPrimitive))
            {
                throw new InvalidSemanticContract("Condition operands must have compatible scalar types; ordering requires numbers and equality requires text, enum, number or boolean.");
            }
        }

        void ValidateDateCondition(SemanticComparison comparison, SemanticTypeReference left, SemanticTypeReference right, SemanticPrimitiveType primitive, bool allowed)
        {
            if (!allowed || !comparison.Left.Property.IsSet || comparison.Left.Read is not null || comparison.Right.Read is not null ||
                left.IsCollection || left.IsOptional || right.IsCollection || right.IsOptional)
            {
                throw new InvalidSemanticContract("Date conditions require required scalar command properties in require or produces when.");
            }
            if (comparison.Right.Value is { } value) SemanticDateComparison.ValidateConstant(value, primitive);
            else if (UnderlyingPrimitive(right) != primitive)
                throw new InvalidSemanticContract("Date condition properties must have the same primitive.");
        }

        void ValidateUuidCondition(SemanticComparison comparison, SemanticTypeReference left, SemanticTypeReference right, bool allowed)
        {
            if (!allowed || !comparison.Left.Property.IsSet || comparison.Operator is not (SemanticComparisonOperator.Equal or SemanticComparisonOperator.NotEqual) ||
                left.IsCollection || left.IsOptional || right.IsCollection || right.IsOptional)
            {
                throw new InvalidSemanticContract("Uuid conditions require == or != between required scalar operands in require or produces when.");
            }
            if (comparison.Right.Value is { } value)
            {
                if (value is not SemanticTextValue text || !SemanticValueRules.ValidateText(text.Value, SemanticPrimitiveType.Uuid))
                    throw new InvalidSemanticContract("A Uuid condition constant must be a canonical lowercase hyphenated Uuid.");
                return;
            }
            if (UnderlyingPrimitive(right) != SemanticPrimitiveType.Uuid)
                throw new InvalidSemanticContract("Uuid condition operands must both be Uuid.");
            if (left.Kind == SemanticTypeReferenceKind.Concept && right.Kind == SemanticTypeReferenceKind.Concept && left.Target != right.Target)
                throw new InvalidSemanticContract("Uuid condition operands that are both concepts must be the same concept.");
        }

        SemanticTypeReference ConditionOperandType(SemanticConditionOperand operand, Dictionary<SemanticId, SemanticProperty> properties)
        {
            if (operand?.Member is not null) throw new InvalidSemanticContract("Only a query membership filter can select a collection member.");
            if (operand is null || operand.Property.IsSet == (operand.Value is not null))
                throw new InvalidSemanticContract("A condition operand must set exactly one property or constant.");
            if (operand.Read is { } read)
            {
                if (!operand.Property.IsSet) throw new InvalidSemanticContract("A read condition operand must reference a view property.");
                return ResolveDecisionReadProperty(read, operand.Property);
            }
            if (operand.Property.IsSet)
            {
                if (!properties.TryGetValue(operand.Property, out var property)) throw new InvalidSemanticContract("Condition property is not a command property.");
                return property.Type;
            }

            ValidateValueVariant(operand.Value!);
            return operand.Value switch
            {
                SemanticTextValue => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text),
                SemanticBooleanValue => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Boolean),
                SemanticNumberValue => SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.DecimalNumber),
                _ => throw new InvalidSemanticContract("Condition constants must be text, number or boolean.")
            };
        }

        void ValidateTags(ImmutableArray<string> tags)
        {
            if (tags.IsDefault || tags.Any(string.IsNullOrWhiteSpace)) throw new InvalidSemanticContract("Append tags must be nonempty literal text.");
        }
    }
}
