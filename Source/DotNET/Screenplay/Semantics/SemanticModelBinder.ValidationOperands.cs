// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static string? OperandMismatch(SemanticValue operand, SemanticValidationRuleKind kind, ValidationSubject subject)
        {
            if (kind == SemanticValidationRuleKind.Checksum)
            {
                return IsChecksumOperand(operand) ? null : "requires luhn, mod11 or mod97";
            }

            if (operand is SemanticNullValue)
            {
                return "cannot be null - use 'not empty' to require a value";
            }

            if (kind == SemanticValidationRuleKind.DecimalPlaces)
            {
                return IsDecimalPlacesOperand(operand)
                    ? null
                    : "must be a whole number of decimal places from 0 to 28";
            }

            if (IsLengthOperand(kind, subject))
            {
                return operand is SemanticNumberValue { Value: >= 0 } length && IsWhole(length.Value)
                    ? null
                    : "must be a non-negative whole number because it is a text length";
            }

            return LiteralMismatch(operand, subject);
        }

        static bool IsChecksumOperand(SemanticValue operand) =>
            operand is SemanticTextValue algorithm && (algorithm.Value == "luhn" || algorithm.Value == "mod11" || algorithm.Value == "mod97");

        static bool IsLengthOperand(SemanticValidationRuleKind kind, ValidationSubject subject) =>
            kind == SemanticValidationRuleKind.Length || (subject.IsText && kind is SemanticValidationRuleKind.Maximum or SemanticValidationRuleKind.Minimum);

        static bool IsDecimalPlacesOperand(SemanticValue operand) =>
            operand is SemanticNumberValue { Value: >= 0 and <= 28 } places && IsWhole(places.Value);

        static bool IsWhole(decimal number) => decimal.Truncate(number) == number;

        static string? LiteralMismatch(SemanticValue operand, ValidationSubject subject) => (subject.Primitive, operand) switch
        {
            (SemanticPrimitiveType.WholeNumber, SemanticNumberValue number) when IsWhole(number.Value) => null,
            (SemanticPrimitiveType.DecimalNumber, SemanticNumberValue) => null,
            (SemanticPrimitiveType.Boolean, SemanticBooleanValue) => null,
            (SemanticPrimitiveType.Text, SemanticTextValue text) => TextOperandMismatch(text, subject),
            _ => $"must be a {TypeName(subject.Primitive)} to match what it is compared with"
        };

        static string? TextOperandMismatch(SemanticTextValue text, ValidationSubject subject) =>
            subject.Values.IsEmpty || subject.Values.Contains(text.Value, StringComparer.Ordinal)
                ? null
                : "must be a declared member of the enumeration";

        static string TypeName(SemanticPrimitiveType primitive) => primitive switch
        {
            SemanticPrimitiveType.WholeNumber => "whole number",
            SemanticPrimitiveType.DecimalNumber => "number",
            SemanticPrimitiveType.Boolean => "boolean",
            SemanticPrimitiveType.Text => "text value",
            _ => "value of the same type"
        };

        static string MissingOperandReason(ExpressionSyntax? value) => value is PathExpressionSyntax path && string.Equals(path.Path, "today", StringComparison.Ordinal)
            ? $"'today' has no runtime value because {NoDateValue}"
            : "the operand must be a literal value, and property references are not admitted";

        SemanticValue? BindValidationOperand(
            ValidationRuleSyntax rule,
            SemanticValidationRuleKind kind,
            ValidationSubject subject,
            string spelling)
        {
            var operand = rule.Value switch
            {
                LiteralExpressionSyntax literal => BindLiteral(literal),
                PathExpressionSyntax path when subject.Values.Contains(path.Path, StringComparer.Ordinal) => SemanticValue.Text(path.Path),
                _ => null
            };

            if (operand is null)
            {
                var reason = MissingOperandReason(rule.Value);
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"Validation rule '{spelling}' on {subject.Description} is not admitted: {reason}.", rule.Location);
                return null;
            }

            if (OperandMismatch(operand, kind, subject) is { } mismatch)
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"The '{spelling}' operand on {subject.Description} {mismatch}.", rule.Location);
                return null;
            }

            return operand;
        }
    }
}
