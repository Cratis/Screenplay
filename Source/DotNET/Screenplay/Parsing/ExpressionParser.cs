// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses value expressions - both the host language mapping sources and the projection sub-language expressions.
/// </summary>
internal static partial class ExpressionParser
{
    const string CausedByMember = "causedBy";
    const string LiteralPrefix = "literal ";

    /// <summary>
    /// Parses an expression as used inside a projection body.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="text">The expression text.</param>
    /// <param name="location">The <see cref="SourceLocation"/> of the expression.</param>
    /// <param name="projectionTemplate">Whether to enforce the projection-specific template rules.</param>
    /// <returns>The parsed <see cref="ExpressionSyntax"/>.</returns>
    public static ExpressionSyntax ParseProjectionExpression(ParserContext context, string text, SourceLocation location, bool projectionTemplate = true)
    {
        text = text.Trim();
        if (text.StartsWith('`'))
        {
            return ParseTemplate(context, text, location, projectionTemplate);
        }

        var hasLiteralPrefix = text.StartsWith(LiteralPrefix, StringComparison.Ordinal);
        var operand = hasLiteralPrefix ? text[LiteralPrefix.Length..].Trim() : text;
        if (context.SourceOptions.NumericMode == NumericMode.Exact && IsInlineStructuredValue(operand))
        {
            return ParseMappingSource(context, operand, location);
        }

        return hasLiteralPrefix
            ? ParseProjectionLiteral(context, text, operand, location)
            : ParseProjectionOperand(context, text, location);
    }

    /// <summary>
    /// Parses <c>$result.&lt;field&gt;</c>, <c>$outcome</c>, <c>$failure.&lt;member&gt;</c> and <c>$trigger.&lt;value&gt;</c>.
    /// </summary>
    /// <param name="text">The trimmed expression text.</param>
    /// <param name="location">The <see cref="SourceLocation"/> of the expression.</param>
    /// <returns>The <see cref="InvocationValueExpressionSyntax"/>, or <c>null</c> when the text is not an invocation value.</returns>
    public static InvocationValueExpressionSyntax? TryParseInvocationValue(string text, SourceLocation location)
    {
        foreach (var source in new[] { "result", "outcome", "failure", "trigger" })
        {
            var prefix = $"${source}";
            if (text == prefix) return new(source, string.Empty, location);
            if (text.StartsWith(prefix + ".", StringComparison.Ordinal) && text.Length > prefix.Length + 1) return new(source, text[(prefix.Length + 1)..], location);
        }

        return null;
    }

    internal static PathExpressionSyntax? ParseProjectionPayloadPath(Group capture, SourceLocation location)
    {
        var trimmed = capture.Value.Trim();
        return PathRegex().IsMatch(trimmed) && ParseLiteral(trimmed, location) is null
            ? new(trimmed.Replace("@", string.Empty, StringComparison.Ordinal), location)
            : null;
    }

    static ExpressionSyntax? TryParseRefusalOrInvocation(string text, SourceLocation location) => text switch
    {
        "$refusal" => new RefusalExpressionSyntax(string.Empty, location),
        _ when text.StartsWith("$refusal.", StringComparison.Ordinal) => new RefusalExpressionSyntax(text["$refusal.".Length..], location),
        _ => TryParseInvocationValue(text, location)
    };

    static ExpressionSyntax ParseProjectionLiteral(ParserContext context, string text, string operand, SourceLocation location)
    {
        if (ParseLiteral(context, operand, location) is { } literal)
        {
            return literal;
        }

        context.Error(DiagnosticCodes.ExpectedLiteralValue, $"Expected a literal value after 'literal', got '{operand}'", location);
        return new RawExpressionSyntax(text, location);
    }

    static ExpressionSyntax ParseProjectionOperand(ParserContext context, string text, SourceLocation location)
    {
        var expression = TryParseRefusalOrInvocation(text, location)
            ?? TryParseProjectionContext(context, text, location)
            ?? ParseLiteral(context, text, location);
        if (expression is not null)
        {
            return expression;
        }

        if (PathRegex().IsMatch(text))
        {
            return new PathExpressionSyntax(text.Replace("@", string.Empty, StringComparison.Ordinal), location);
        }

        context.Error(DiagnosticCodes.InvalidExpression, $"Invalid expression '{text}'", location);
        return new RawExpressionSyntax(text, location);
    }

    static ExpressionSyntax? TryParseProjectionContext(ParserContext context, string text, SourceLocation location) => text switch
    {
        "$eventSourceId" => new EventSourceIdExpressionSyntax(location),
        _ when text.StartsWith("$eventContext.", StringComparison.Ordinal) => ParseEventContext(context, text["$eventContext.".Length..], location),
        "$causedBy" => new CausedByExpressionSyntax(null, location),
        _ when text.StartsWith("$causedBy.", StringComparison.Ordinal) => ParseCausedBy(context, text["$causedBy.".Length..], location),
        _ => null
    };

    static EventContextExpressionSyntax ParseEventContext(ParserContext context, string path, SourceLocation location)
    {
        EventContextPathValidator.Validate(context, path, location);
        return new(path, location);
    }

    static CausedByExpressionSyntax ParseCausedBy(ParserContext context, string property, SourceLocation location)
    {
        // The short form reads the same identity as $eventContext.causedBy, so it admits what the catalog lists below it.
        var resolution = EventContextCatalog.Resolve($"{CausedByMember}.{property}");
        if (!resolution.IsKnown)
        {
            context.Error(
                DiagnosticCodes.UnknownCausedByProperty,
                resolution.Expected.Count == 0
                    ? $"Unknown $causedBy property '{property}' - '{resolution.Member?.Name}' has no members"
                    : $"Unknown $causedBy property '{property}' - expected {string.Join(", ", resolution.Expected.Select(member => member.Name))}",
                location);
        }

        return new(property, location);
    }

    [GeneratedRegex(@"^@?[A-Za-z_]\w*(\.@?[A-Za-z_$]\w*)*$", RegexOptions.NonBacktracking)]
    private static partial Regex PathRegex();
}
