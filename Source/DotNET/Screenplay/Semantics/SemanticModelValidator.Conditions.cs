// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    private sealed partial class ValidationContext
    {
        static bool IsNumber(SemanticPrimitiveType primitive) => primitive is SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber;

        static bool AreRequiredScalars(SemanticTypeReference left, SemanticTypeReference right) =>
            !left.IsCollection && !right.IsCollection && !left.IsOptional && !right.IsOptional;

        static bool AreCompatibleScalars(SemanticTypeReference left, SemanticTypeReference right, SemanticPrimitiveType leftPrimitive, SemanticPrimitiveType rightPrimitive) =>
            AreRequiredScalars(left, right) &&
            (leftPrimitive == rightPrimitive || (IsNumber(leftPrimitive) && IsNumber(rightPrimitive)));

        static bool HasReadOperand(SemanticComparison comparison) => comparison.Left.Read is not null || comparison.Right.Read is not null;

        static bool IsEqualityOperator(SemanticComparisonOperator comparisonOperator) =>
            comparisonOperator is SemanticComparisonOperator.Equal or SemanticComparisonOperator.NotEqual;

        static bool SupportsOperator(SemanticComparisonOperator comparisonOperator, SemanticPrimitiveType primitive) =>
            IsNumber(primitive) ||
            (primitive is SemanticPrimitiveType.Text or SemanticPrimitiveType.Boolean && IsEqualityOperator(comparisonOperator));

        static void ValidateUuidConstant(SemanticValue value)
        {
            if (value is not SemanticTextValue text || !SemanticValueRules.ValidateText(text.Value, SemanticPrimitiveType.Uuid))
                throw new InvalidSemanticContract("A Uuid condition constant must be a canonical lowercase hyphenated Uuid.");
        }

        static void ValidatePresenceTest(SemanticComparison comparison, Dictionary<SemanticId, SemanticProperty> properties)
        {
            if (!SemanticPresence.IsTest(comparison) || !properties.TryGetValue(comparison.Left.Property, out var property) || !property.Type.IsOptional)
                throw new InvalidSemanticContract("A presence test compares a direct optional command property on the left with null, using == or !=.");
        }

        void ValidateCondition(SemanticCondition condition, Dictionary<SemanticId, SemanticProperty> properties, int depth = 0, bool allowCommandComparisons = false, bool allowArithmeticReads = false, bool allowPresence = false)
        {
            if (depth > 32) throw new InvalidSemanticContract("Condition nesting exceeds the portable limit of 32.");
            switch (condition)
            {
                case SemanticLogicalCondition logical:
                    if (!Enum.IsDefined(logical.Operator)) throw new InvalidSemanticContract("Unknown logical condition operator.");
                    ValidateCondition(logical.Left, properties, depth + 1, allowCommandComparisons, allowArithmeticReads, allowPresence);
                    ValidateCondition(logical.Right, properties, depth + 1, allowCommandComparisons, allowArithmeticReads, allowPresence);
                    break;
                case SemanticComparison comparison when allowPresence && SemanticPresence.ComparesNull(comparison):
                    ValidatePresenceTest(comparison, properties);
                    break;
                case SemanticComparison comparison:
                    ValidateComparison(comparison, properties, allowCommandComparisons, allowArithmeticReads);
                    break;
                default: throw new InvalidSemanticContract("Unknown condition node.");
            }
        }

        void ValidateComparison(SemanticComparison comparison, Dictionary<SemanticId, SemanticProperty> properties, bool allowCommandComparisons, bool allowArithmeticReads = false)
        {
            if (IsCallerOperand(comparison.Left) || IsCallerOperand(comparison.Right))
                throw new InvalidSemanticContract("Caller operands are admitted only in policy state conditions.");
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
            ValidateScalarComparison(comparison, properties, allowCommandComparisons);
        }

        void ValidateScalarComparison(SemanticComparison comparison, Dictionary<SemanticId, SemanticProperty> properties, bool allowCommandComparisons)
        {
            if (!Enum.IsDefined(comparison.Operator)) throw new InvalidSemanticContract("Unknown comparison operator.");
            var left = ConditionOperandType(comparison.Left, properties);
            var right = ConditionOperandType(comparison.Right, properties);
            var leftPrimitive = UnderlyingPrimitive(left);
            if (SemanticDateComparison.IsChronological(leftPrimitive) && _semanticVersion.IsAtLeast(SemanticVersion.V26))
            {
                ValidateDateCondition(comparison, left, right, leftPrimitive, allowCommandComparisons);
                return;
            }
            if (leftPrimitive == SemanticPrimitiveType.Uuid && _semanticVersion.IsAtLeast(SemanticVersion.V28))
            {
                ValidateUuidCondition(comparison, left, right, allowCommandComparisons);
                return;
            }
            if (!AreCompatibleScalars(left, right, leftPrimitive, UnderlyingPrimitive(right)) || !SupportsOperator(comparison.Operator, leftPrimitive))
            {
                throw new InvalidSemanticContract("Condition operands must have compatible scalar types; ordering requires numbers and equality requires text, enum, number or boolean.");
            }
        }

        void ValidateDateCondition(SemanticComparison comparison, SemanticTypeReference left, SemanticTypeReference right, SemanticPrimitiveType primitive, bool allowed)
        {
            if (!allowed || !comparison.Left.Property.IsSet || HasReadOperand(comparison) || !AreRequiredScalars(left, right))
            {
                throw new InvalidSemanticContract("Date conditions require required scalar command properties in require or produces when.");
            }
            if (comparison.Right.Value is { } value) SemanticDateComparison.ValidateConstant(value, primitive);
            else if (UnderlyingPrimitive(right) != primitive)
                throw new InvalidSemanticContract("Date condition properties must have the same primitive.");
        }

        void ValidateUuidCondition(SemanticComparison comparison, SemanticTypeReference left, SemanticTypeReference right, bool allowed)
        {
            if (!allowed || !comparison.Left.Property.IsSet || !IsEqualityOperator(comparison.Operator) || !AreRequiredScalars(left, right))
            {
                throw new InvalidSemanticContract("Uuid conditions require == or != between required scalar operands in require or produces when.");
            }
            if (comparison.Right.Value is { } value)
            {
                ValidateUuidConstant(value);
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
            if (operand.Read is { } read) return ConditionReadType(read, operand.Property);
            if (!operand.Property.IsSet) return ConditionConstantType(operand.Value!);
            if (!properties.TryGetValue(operand.Property, out var property)) throw new InvalidSemanticContract("Condition property is not a command property.");

            return property.Type;
        }

        SemanticTypeReference ConditionReadType(string read, SemanticId property)
        {
            if (!property.IsSet) throw new InvalidSemanticContract("A read condition operand must reference a view property.");

            return ResolveDecisionReadProperty(read, property);
        }

        SemanticTypeReference ConditionConstantType(SemanticValue value)
        {
            ValidateValueVariant(value);
            return value switch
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
