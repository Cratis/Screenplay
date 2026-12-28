// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static SemanticConditionOperand? StateCallerOperand(ExpressionSyntax expression) => (expression as IdentityExpressionSyntax)?.Path switch
        {
            "id" => new(default, null) { CallerId = true },
            "userName" => new(default, null) { CallerUserName = true },
            _ => null
        };

        static bool IsStateText(ValidationSubject subject) =>
            subject is { IsCollection: false, Primitive: SemanticPrimitiveType.Text } && subject.Values.IsDefaultOrEmpty;

        static bool IsStateTextCollection(ValidationSubject subject) =>
            subject is { IsCollection: true, IsDate: false, Primitive: SemanticPrimitiveType.Text };

        static bool IsStateOrdering(ComparisonOperator op) => op is
            ComparisonOperator.GreaterThan or ComparisonOperator.GreaterThanOrEqual or ComparisonOperator.LessThan or ComparisonOperator.LessThanOrEqual;

        static bool IsStateEquality(ComparisonOperator op) => op is ComparisonOperator.Equal or ComparisonOperator.NotEqual;

        static bool SupportsStateComparison(ComparisonOperator op, ValidationSubject subject)
        {
            if (subject is { IsCollection: true } or { IsDate: true }) return false;
            if (IsStateOrdering(op)) return subject.IsNumber;
            return IsStateEquality(op) && (subject.IsNumber || subject.Primitive is SemanticPrimitiveType.Text or SemanticPrimitiveType.Boolean);
        }

        static SemanticComparisonOperator StateScalarOperator(ComparisonOperator op) => op switch
        {
            ComparisonOperator.Equal => SemanticComparisonOperator.Equal,
            ComparisonOperator.NotEqual => SemanticComparisonOperator.NotEqual,
            ComparisonOperator.GreaterThan => SemanticComparisonOperator.GreaterThan,
            ComparisonOperator.GreaterThanOrEqual => SemanticComparisonOperator.GreaterThanOrEqual,
            ComparisonOperator.LessThan => SemanticComparisonOperator.LessThan,
            _ => SemanticComparisonOperator.LessThanOrEqual
        };

        SemanticStatePolicyCondition? BindStatePolicyCondition(StateConditionSyntax state)
        {
            var comparison = state.Comparison;
            var parts = comparison.Left.Split('.');
            if (comparison.LeftExpression is not null || parts.Length != 2 || !_policyReads.TryGetValue(parts[0], out var read))
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"State condition operand '{comparison.Left}' must be '<read alias>.<property>' of a read the policy declares; the caller's identifier ($identity.id) and user name ($identity.userName) are admitted on the right of a text comparison, and artifact operands are not yet admitted.", comparison.Location);
                return null;
            }

            var view = _readModels.Values.Single(candidate => candidate.Model.Id == read.ReadModel);
            if (!view.Properties.TryGetValue(parts[1], out var property))
            {
                Error(DiagnosticCodes.InvalidSemanticBinding, $"State condition path '{comparison.Left}' does not resolve to a property of the read model.", comparison.Location);
                return null;
            }

            var subject = CommandValidationSubject(property.Name, property.Type);
            var left = new SemanticConditionOperand(property.Id, null) { Read = read.Name };
            return comparison.Operator is ComparisonOperator.Contains or ComparisonOperator.StartsWith
                ? BindStateTextComparison(comparison, subject, left, property.Type.IsOptional)
                : BindStateScalarComparison(comparison, subject, left, property.Type.IsOptional);
        }

        SemanticStatePolicyCondition? BindStateTextComparison(ComparisonConditionSyntax comparison, ValidationSubject subject, SemanticConditionOperand left, bool optional)
        {
            var contains = comparison.Operator == ComparisonOperator.Contains;
            var supportsText = IsStateText(subject) || (contains && IsStateTextCollection(subject));
            var literal = optional || !supportsText ? null : BindStateTextLiteral(comparison.Right);
            if (literal is null)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"State condition '{comparison.Left} {(contains ? "contains" : "starts with")}' needs a required text property or a required text collection on the left and a text constant on the right.", comparison.Location);
                return null;
            }

            var op = contains ? SemanticComparisonOperator.Contains : SemanticComparisonOperator.StartsWith;
            return new(new SemanticComparison(left, op, new(default, literal)));
        }

        SemanticTextValue? BindStateTextLiteral(ExpressionSyntax expression) =>
            expression is LiteralExpressionSyntax literal ? BindLiteral(literal) as SemanticTextValue : null;

        SemanticStatePolicyCondition? BindStateScalarComparison(ComparisonConditionSyntax comparison, ValidationSubject subject, SemanticConditionOperand left, bool optional)
        {
            if (optional || !SupportsStateComparison(comparison.Operator, subject))
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"State condition on '{comparison.Left}' is not admitted: ordering requires numbers; equality requires a required scalar text, enumeration, number or boolean; text conditions use 'contains' or 'starts with'.", comparison.Location);
                return null;
            }

            return StateCallerOperand(comparison.Right) is { } caller
                ? BindStateCallerComparison(comparison, subject, left, caller)
                : BindStateConstantComparison(comparison, subject, left);
        }

        SemanticStatePolicyCondition? BindStateCallerComparison(ComparisonConditionSyntax comparison, ValidationSubject subject, SemanticConditionOperand left, SemanticConditionOperand caller)
        {
            if (!IsStateEquality(comparison.Operator) || !IsStateText(subject))
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"State condition on '{comparison.Left}' compares with the caller's identifier ($identity.id) or user name ($identity.userName), which needs a required text property and '==' or '!='.", comparison.Right.Location);
                return null;
            }

            return new(new SemanticComparison(left, StateScalarOperator(comparison.Operator), caller));
        }

        SemanticStatePolicyCondition? BindStateConstantComparison(ComparisonConditionSyntax comparison, ValidationSubject subject, SemanticConditionOperand left)
        {
            var value = comparison.Right switch
            {
                LiteralExpressionSyntax literal => BindLiteral(literal),
                PathExpressionSyntax path when subject.Values.Contains(path.Path, StringComparer.Ordinal) => SemanticValue.Text(path.Path),
                _ => null
            };
            if (value is null or SemanticNullValue || OperandMismatch(value, SemanticValidationRuleKind.Equal, subject) is not null)
            {
                Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"State condition on '{comparison.Left}' must compare with a constant of the property's scalar type or with $identity.id or $identity.userName; other caller details, artifact and read operands are not yet admitted.", comparison.Right.Location);
                return null;
            }

            return new(new SemanticComparison(left, StateScalarOperator(comparison.Operator), new(default, value)));
        }
    }
}
