// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    private sealed partial class BindingContext
    {
        static readonly FrozenDictionary<ValidationRuleKind, (SemanticValidationRuleKind Kind, string Spelling)> _validationRules =
            new Dictionary<ValidationRuleKind, (SemanticValidationRuleKind Kind, string Spelling)>
            {
                [ValidationRuleKind.NotEmpty] = (SemanticValidationRuleKind.NotEmpty, "not empty"),
                [ValidationRuleKind.Max] = (SemanticValidationRuleKind.Maximum, "max"),
                [ValidationRuleKind.Min] = (SemanticValidationRuleKind.Minimum, "min"),
                [ValidationRuleKind.GreaterThan] = (SemanticValidationRuleKind.GreaterThan, ">"),
                [ValidationRuleKind.GreaterThanOrEqual] = (SemanticValidationRuleKind.GreaterThanOrEqual, ">="),
                [ValidationRuleKind.LessThan] = (SemanticValidationRuleKind.LessThan, "<"),
                [ValidationRuleKind.LessThanOrEqual] = (SemanticValidationRuleKind.LessThanOrEqual, "<="),
                [ValidationRuleKind.Equal] = (SemanticValidationRuleKind.Equal, "=="),
                [ValidationRuleKind.NotEqual] = (SemanticValidationRuleKind.NotEqual, "!="),
                [ValidationRuleKind.Length] = (SemanticValidationRuleKind.Length, "length =="),
                [ValidationRuleKind.Matches] = (SemanticValidationRuleKind.Matches, "matches"),
                [ValidationRuleKind.Contains] = (SemanticValidationRuleKind.Contains, "contains"),
                [ValidationRuleKind.NotContains] = (SemanticValidationRuleKind.NotContains, "not contains"),
                [ValidationRuleKind.StartsWith] = (SemanticValidationRuleKind.StartsWith, "starts with"),
                [ValidationRuleKind.EndsWith] = (SemanticValidationRuleKind.EndsWith, "ends with"),
                [ValidationRuleKind.DecimalPlaces] = (SemanticValidationRuleKind.DecimalPlaces, "decimals <="),
                [ValidationRuleKind.Checksum] = (SemanticValidationRuleKind.Checksum, "checksum"),
                [ValidationRuleKind.AllGreaterThan] = (SemanticValidationRuleKind.AllGreaterThan, "all >"),
                [ValidationRuleKind.AllGreaterThanOrEqual] = (SemanticValidationRuleKind.AllGreaterThanOrEqual, "all >="),
                [ValidationRuleKind.Rule] = (SemanticValidationRuleKind.Unknown, "rule"),
            }.ToFrozenDictionary();

        static (SemanticValidationRuleKind Kind, string Spelling) ValidationRule(ValidationRuleKind kind) =>
            _validationRules.TryGetValue(kind, out var rule) ? rule : (SemanticValidationRuleKind.Unknown, kind.ToString());

        static SemanticValidationRuleKind Kind(ValidationRuleKind kind) => ValidationRule(kind).Kind;

        static string Spelling(ValidationRuleKind kind) => ValidationRule(kind).Spelling;

        static SemanticValidationSeverity Severity(ValidationSeverity severity) => severity switch
        {
            ValidationSeverity.Error => SemanticValidationSeverity.Error,
            ValidationSeverity.Information => SemanticValidationSeverity.Information,
            ValidationSeverity.Warning => SemanticValidationSeverity.Warning,
            _ => throw new InvalidSemanticContract($"Unknown validation severity '{severity}'.")
        };

        static bool BindsDateComparison(ValidationRuleSyntax rule, SemanticId property, ValidationSubject subject, SemanticValidationRuleKind kind) =>
            subject.IsChronological && property.IsSet && SemanticDateComparison.IsComparison(kind) && rule.Value is LiteralExpressionSyntax;

        /// <summary>
        /// Binds one declarative rule to ESM, or reports precisely why it cannot bind.
        /// </summary>
        /// <param name="rule">The rule syntax.</param>
        /// <param name="property">The constrained property, or a default identity for a concept's own value.</param>
        /// <param name="subject">What the rule constrains.</param>
        /// <param name="requirementId">The identity of a named rule requirement, when admitted.</param>
        /// <returns>The bound rule, or <see langword="null"/> after reporting a diagnostic.</returns>
        /// <remarks>
        /// Chronicle carries no comparison, length or pattern rule algebra - these rules are a Screenplay and
        /// application-layer concern, so ESM defines their meaning itself. Operands are concrete literals typed
        /// against the subject; a bound on text constrains its length and takes a whole-number operand.
        /// </remarks>
        SemanticValidationRule? BindValidationRule(ValidationRuleSyntax rule, SemanticId property, ValidationSubject subject, string? requirementId = null)
        {
            ValidateStringKey(rule.Message, rule.Location);
            if (rule.Rule == ValidationRuleKind.Rule)
            {
                return BindNamedValidationRule(rule, property, subject, requirementId);
            }

            var (kind, spelling) = ValidationRule(rule.Rule);
            if (BindsDateComparison(rule, property, subject, kind))
            {
                return BindDateRule(rule, property, subject);
            }

            if (Inadmissible(kind, subject) is { } reason)
            {
                Error(
                    kind == SemanticValidationRuleKind.NotEmpty ? DiagnosticCodes.InvalidSemanticBinding : DiagnosticCodes.UnsupportedSemanticSyntax,
                    $"Validation rule '{spelling}' on {subject.Description} is not admitted: {reason}.",
                    rule.Location);
                return null;
            }

            if (kind == SemanticValidationRuleKind.NotEmpty)
            {
                return new(property, kind, null, rule.Message) { Severity = Severity(rule.Severity) };
            }

            if (kind == SemanticValidationRuleKind.Matches)
            {
                return BindMatchRule(rule, property, subject);
            }

            var operand = BindValidationOperand(rule, kind, subject, spelling);
            return operand is null ? null : new(property, kind, operand, rule.Message) { Severity = Severity(rule.Severity) };
        }

        SemanticValidationRule? BindNamedValidationRule(ValidationRuleSyntax rule, SemanticId property, ValidationSubject subject, string? requirementId)
        {
            var name = (rule.Value as PathExpressionSyntax)?.Path ?? string.Empty;
            if (requirementId is not null)
            {
                UsesV3 = true;
                return new(property, SemanticValidationRuleKind.RulePredicate, null, rule.Message)
                {
                    Name = name,
                    RequirementId = requirementId,
                    Severity = Severity(rule.Severity)
                };
            }

            Error(
                DiagnosticCodes.UnsupportedSemanticSyntax,
                $"Named validation rule '{name}' on {subject.Description} has no portable meaning - its logic lives outside the document.",
                rule.Location);
            return null;
        }
    }
}
