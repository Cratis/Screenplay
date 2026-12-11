// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        SemanticComparison? BindArithmeticCondition(
            ComparisonConditionSyntax comparison,
            ArithmeticExpressionSyntax arithmetic,
            Dictionary<string, SemanticProperty> properties,
            bool allowReadPaths,
            string position)
        {
            if (position is not ("require" or "produces when") || comparison.Operator is ComparisonOperator.Contains or ComparisonOperator.StartsWith)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, "Left-side arithmetic requires a numeric comparison in 'require' or 'produces when'.", comparison.Location);
                return null;
            }

            var reversed = new Stack<(int Sign, ExpressionSyntax Expression)>();
            ExpressionSyntax first = arithmetic;
            while (first is ArithmeticExpressionSyntax operation)
            {
                reversed.Push((operation.Operator == "+" ? 1 : -1, operation.Right));
                first = operation.Left;
            }
            reversed.Push((1, first));

            var result = SemanticPrimitiveType.WholeNumber;
            var terms = ImmutableArray.CreateBuilder<SemanticArithmeticTerm>(reversed.Count);
            foreach (var (sign, expression) in reversed)
            {
                if (BindNumericConditionOperand(expression, properties, allowReadPaths, position) is not { } term) return null;
                if (term.Type == SemanticPrimitiveType.DecimalNumber) result = term.Type;
                terms.Add(new(sign, term.Operand));
            }

            if (BindNumericConditionOperand(comparison.Right, properties, allowReadPaths, position) is not { } right) return null;
            if (right.Operand.Property.IsSet && right.Type != result)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, "The right-hand property must have the same numeric type as the arithmetic result.", comparison.Right.Location);
                return null;
            }

            return new SemanticComparison(new(default, null) { Arithmetic = terms.MoveToImmutable() }, ComparisonOperatorFor(comparison.Operator), right.Operand);
        }

        (SemanticConditionOperand Operand, SemanticPrimitiveType Type)? BindNumericConditionOperand(
            ExpressionSyntax expression, Dictionary<string, SemanticProperty> properties, bool allowReadPaths, string position)
        {
            if (expression is LiteralExpressionSyntax { Value: double value })
            {
                return BindNumericConditionLiteral(value, expression.Location);
            }

            if (expression is PathExpressionSyntax path && path.Path is not ("now" or "today"))
            {
                if (properties.TryGetValue(path.Path, out var property) && NumericConditionProperty(property) is { } type)
                    return (new(property.Id, null), type);
                if (allowReadPaths && path.Path.Contains('.'))
                {
                    if (BindReadPath(path.Path, path.Location, position) is not { } read) return null;
                    if (NumericConditionProperty(read.Property) is { } readType) return (new(read.Property.Id, null) { Read = read.Read }, readType);
                }
            }

            Error(DiagnosticCodes.UnsupportedSemanticSyntax, "An arithmetic comparison operand must be a required scalar Int or Decimal command property or numeric literal; protected read values are allowed only in 'require'. Clock operands cannot be mixed with numeric arithmetic.", expression.Location);
            return null;
        }

        SemanticPrimitiveType? NumericConditionProperty(SemanticProperty property) =>
            !property.Type.IsOptional && !property.Type.IsCollection &&
            CommandValidationSubject(property.Name, property.Type).Primitive is (SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber) and var type
                ? type
                : null;

        (SemanticConditionOperand Operand, SemanticPrimitiveType Type)? BindNumericConditionLiteral(double value, SourceLocation location)
        {
            try
            {
                var number = BindNumber(value);
                return (new(default, SemanticValue.Number(number)), decimal.Truncate(number) == number ? SemanticPrimitiveType.WholeNumber : SemanticPrimitiveType.DecimalNumber);
            }
            catch (OverflowException)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, "A numeric literal in an arithmetic comparison must fit in the ESM Decimal range.", location);
                return null;
            }
        }
    }
}
