// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    internal static bool UsesConditionArithmetic(SemanticApplication application) => application.Modules.SelectMany(module => module.Features).SelectMany(Slices)
        .SelectMany(slice => slice.Commands)
        .Any(command => command.Requirements.Any(requirement => UsesArithmetic(requirement.Condition)) ||
                        command.Produces.Any(produced => UsesArithmetic(produced.When)));

    static bool UsesArithmetic(SemanticCondition? condition) => condition switch
    {
        SemanticLogicalCondition logical => UsesArithmetic(logical.Left) || UsesArithmetic(logical.Right),
        SemanticComparison comparison => !comparison.Left.Arithmetic.IsDefault,
        _ => false
    };

    private sealed partial class ValidationContext
    {
        void ValidateArithmeticComparison(SemanticComparison comparison, Dictionary<SemanticId, SemanticProperty> properties, bool allowed, bool allowReads)
        {
            var left = comparison.Left;
            var terms = left.Arithmetic;
            if (!allowed || !_semanticVersion.IsAtLeast(SemanticVersion.V70) || terms.IsDefault || terms.Length is < 2 or > 128 ||
                left.Property.IsSet || left.Value is not null || left.Read is not null || left.Clock is not null || left.DateOf || left.CallerId || left.CallerUserName || left.Member is not null)
            {
                throw new InvalidSemanticContract("Condition arithmetic requires ESM v70 and two to 128 terms on the left of a command comparison.");
            }
            if (!Enum.IsDefined(comparison.Operator) || comparison.Operator is SemanticComparisonOperator.Contains or SemanticComparisonOperator.StartsWith)
                throw new InvalidSemanticContract("Condition arithmetic requires a numeric comparison operator.");

            var result = SemanticPrimitiveType.WholeNumber;
            var first = true;
            foreach (var term in terms)
            {
                if (term is null || term.Sign is not (1 or -1) || (first && term.Sign != 1))
                    throw new InvalidSemanticContract("Arithmetic term signs must be 1 or -1, and the first sign must be 1.");
                first = false;
                if (NumericConditionOperandType(term.Operand, properties, allowReads) == SemanticPrimitiveType.DecimalNumber)
                    result = SemanticPrimitiveType.DecimalNumber;
            }

            var right = NumericConditionOperandType(comparison.Right, properties, allowReads);
            if (comparison.Right.Property.IsSet && right != result)
                throw new InvalidSemanticContract("The right-hand property must have the same numeric type as the arithmetic result.");
        }

        SemanticPrimitiveType NumericConditionOperandType(SemanticConditionOperand operand, Dictionary<SemanticId, SemanticProperty> properties, bool allowReads)
        {
            if (operand?.Arithmetic.IsDefault != true || operand.Clock is not null || operand.DateOf || operand.CallerId || operand.CallerUserName || (!allowReads && operand.Read is not null))
                throw new InvalidSemanticContract("Condition arithmetic takes only numeric operands; reads are allowed only in require.");
            var type = ConditionOperandType(operand, properties);
            var primitive = UnderlyingPrimitive(type);
            if (type.IsCollection || type.IsOptional || !IsNumber(primitive))
                throw new InvalidSemanticContract("Condition arithmetic requires scalar Int or Decimal operands.");
            return operand.Value is SemanticNumberValue number && decimal.Truncate(number.Value) == number.Value
                ? SemanticPrimitiveType.WholeNumber
                : primitive;
        }
    }
}
