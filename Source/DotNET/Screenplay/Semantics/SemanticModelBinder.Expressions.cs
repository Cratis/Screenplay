// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Numerics;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

public sealed partial class SemanticModelBinder
{
    internal static decimal BindNumber(double value)
    {
        var legacy = LegacyNumberLowering.FromDouble(value);

        // Decimal scale can round the shortest round-trip form. Keep it only when the shared
        // activation predicate can distinguish it from legacy lowering in the retained model.
        var exact = decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);

        return SemanticModelValidator.DiffersFromLegacyLowering(exact) ? exact : legacy;
    }

    private sealed partial class BindingContext
    {
        SemanticExpression? BindPropertyExpression(
            ExpressionSyntax expression,
            Dictionary<string, SemanticProperty> properties,
            string description)
        {
            if (expression is PathExpressionSyntax path && properties.TryGetValue(path.Path, out var property))
            {
                return SemanticExpression.Property(SemanticExpressionRootKind.Command, property.Id);
            }

            Error(DiagnosticCodes.UnsupportedSemanticSyntax, $"A {description} must resolve to one command property in ESM v1.", expression.Location);
            return null;
        }

        SemanticExpression? BindExpression(
            ExpressionSyntax expression,
            Dictionary<string, SemanticProperty> properties,
            SemanticExpressionRootKind root,
            string description,
            bool allowReadPaths = false) => expression switch
            {
                PathExpressionSyntax path when properties.TryGetValue(path.Path, out var property) =>
                    SemanticExpression.Property(root, property.Id),
                PathExpressionSyntax path when allowReadPaths && syntax.CommandReadMode is not null && path.Path.Contains('.') => BindReadMapping(path, description),
                LiteralExpressionSyntax literal => SemanticExpression.FromValue(BindLiteral(literal)),
                _ => UnsupportedExpression(expression, description)
            };

        SemanticReadPathExpression? BindReadMapping(PathExpressionSyntax path, string position) =>
            BindReadPath(path.Path, path.Location, position) is { } read ? new SemanticReadPathExpression(read.Read, read.Property.Id) : null;

        SemanticValue BindLiteral(LiteralExpressionSyntax expression) => expression.Value switch
        {
            null => SemanticValue.Null,
            string value => SemanticValue.Text(value),
            bool value => SemanticValue.Boolean(value),
            double value => SemanticValue.Number(LowerNumberLiteral(() => BindNumber(value), expression.Location)),
            _ => throw new InvalidSemanticContract($"Literal value type '{expression.Value.GetType().Name}' is unsupported during semantic binding.")
        };

        SemanticValue BindRouteLiteral(LiteralExpressionSyntax expression) => expression.Value is double value &&
            double.IsFinite(value) && Math.Truncate(value) == value
                ? SemanticValue.Number(LowerNumberLiteral(() => (decimal)new BigInteger(value), expression.Location))
                : BindLiteral(expression);

        /// <summary>
        /// Gets a value indicating whether a numeric literal fell outside the Decimal range and was replaced by a placeholder.
        /// </summary>
        internal bool NumberLiteralOutOfRange { get; private set; }

        decimal LowerNumberLiteral(Func<decimal> lower, SourceLocation location)
        {
            try
            {
                return lower();
            }
            catch (OverflowException)
            {
                NumberLiteralOutOfRange = true;
                Error(
                    DiagnosticCodes.UnsupportedSemanticSyntax,
                    "A numeric literal must fit in the ESM Decimal range; the default numeric mode reads it as a Double, which rounds values near the limit beyond it.",
                    location,
                    DiagnosticArguments.ForIssue("Cratis/Screenplay#285"));

                // Never emitted: the error refuses the specification or the whole compilation.
                return 0m;
            }
        }

        SemanticExpression? UnsupportedExpression(ExpressionSyntax expression, string description)
        {
            var hint = string.Empty;
            if (description == "produced event mapping")
            {
                hint = expression switch
                {
                    PathExpressionSyntax when syntax.CommandReadMode is null => " Read-model paths require the 'command reads protected' preamble (#129).",
                    RawExpressionSyntax => " Computed values are not supported here; take the value as a command property (for example 'dueDate Date'). For a clock-relative date, use 'dueDate = today + 14 days'.",
                    _ => string.Empty
                };
            }

            var guidance = hint.Length > 0 ? new DiagnosticGuidance(null, hint.TrimStart()) : null;
            AddError(Diagnostic.Error(
                DiagnosticCodes.UnsupportedSemanticSyntax,
                $"The {description} expression '{expression.GetType().Name}' is not admitted by ESM v1.{hint}",
                expression.Location) with
            { Guidance = guidance });
            return null;
        }
    }
}
