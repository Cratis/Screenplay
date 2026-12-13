// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class ExpressionParser
{
    /// <summary>
    /// Parses a mapping source expression as used by <c>produces</c> and <c>capture</c> mappings.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="text">The expression text.</param>
    /// <param name="location">The <see cref="SourceLocation"/> of the expression.</param>
    /// <returns>The parsed <see cref="ExpressionSyntax"/>.</returns>
    public static ExpressionSyntax ParseMappingSource(ParserContext context, string text, SourceLocation location)
    {
        text = text.Trim();
        return TryParseRefusalOrInvocation(text, location)
            ?? TryParseMappingContext(context, text, location)
            ?? ParseMappingValue(context, text, location);
    }

    /// <summary>
    /// Parses a <c>property = source</c> mapping line, recording the exact source spans of the right-hand side.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="property">The target property.</param>
    /// <param name="source">The regular expression group capturing the right-hand source text on <paramref name="line"/>.</param>
    /// <param name="line">The <see cref="SourceLine"/> the mapping is declared on.</param>
    /// <param name="clockOperands">Whether this command production can read the clock.</param>
    /// <returns>The parsed <see cref="PropertyMappingSyntax"/> with server-owned source spans.</returns>
    public static PropertyMappingSyntax ParseMapping(ParserContext context, string property, Group source, SourceLine line, bool clockOperands = false)
    {
        var text = source.Value.Trim();
        var start = line.LocationAt(source.Index + (source.Value.Length - source.Value.TrimStart().Length));
        var expression = (clockOperands ? ParseMappingClock(context, text, line.Location) : null)
            ?? ParseMappingSource(context, text, IsInlineStructuredValue(text) ? start : line.Location);
        if (expression is LiteralExpressionSyntax literal)
        {
            expression = literal with { RawLocation = start, RawLength = text.Length };
        }

        return new(property, expression, line.Location)
        {
            SourceLocation = start,
            SourceLength = text.Length
        };
    }

    /// <summary>
    /// Parses a projection mapping's source, retaining the exact span of a literal for workspace edits.
    /// </summary>
    /// <param name="context">The parser context.</param>
    /// <param name="source">The regular expression group containing the source.</param>
    /// <param name="line">The authored source line.</param>
    /// <returns>The parsed projection expression.</returns>
    public static ExpressionSyntax ParseProjectionMappingSource(ParserContext context, Group source, SourceLine line)
    {
        var text = source.Value.Trim();
        var literalPrefix = text.StartsWith(LiteralPrefix, StringComparison.Ordinal) ? text.Length - text[LiteralPrefix.Length..].TrimStart().Length : 0;
        var structured = IsInlineStructuredValue(text[literalPrefix..]);
        var sourceStart = line.LocationAt(source.Index + (source.Value.Length - source.Value.TrimStart().Length) + literalPrefix);
        var expression = ParseProjectionExpression(context, text, structured && context.SourceOptions.NumericMode == NumericMode.Exact ? sourceStart : line.Location);
        if (expression is LiteralExpressionSyntax literal)
        {
            // 'literal ' is projection syntax, not part of the raw literal value.
            expression = literal with { RawLocation = sourceStart, RawLength = text.Length - literalPrefix };
        }

        return expression;
    }

    static bool IsInlineStructuredValue(string text) => text.StartsWith('{') || text.StartsWith('[');

    static ExpressionSyntax? TryParseMappingContext(ParserContext context, string text, SourceLocation location) => text switch
    {
        "$eventSourceId" or "$eventContext.eventSourceId" => ParseProjectionExpression(context, text, location),
        "$identity" or "$identity." => InvalidMappingIdentity(context, text, location),
        _ when text.StartsWith("$identity.", StringComparison.Ordinal) => ParseMappingIdentity(context, text["$identity.".Length..], location),
        _ when text.StartsWith("$context.", StringComparison.Ordinal) => ParseMappingContext(context, text["$context.".Length..], location),
        _ when text.StartsWith("$env.", StringComparison.Ordinal) => new EnvironmentExpressionSyntax(text["$env.".Length..], location),
        _ when text.StartsWith("$strings.", StringComparison.Ordinal) => new StringsExpressionSyntax(text["$strings.".Length..], location),
        _ when text.StartsWith("$.", StringComparison.Ordinal) => new SourceItemExpressionSyntax(text["$.".Length..], location),
        _ => null
    };

    static RawExpressionSyntax InvalidMappingIdentity(ParserContext context, string text, SourceLocation location)
    {
        context.Error(DiagnosticCodes.InvalidExpression, $"Invalid expression '{text}'", location);
        return new(text, location);
    }

    static IdentityExpressionSyntax ParseMappingIdentity(ParserContext context, string path, SourceLocation location)
    {
        if (!context.DeferIdentityValidation)
        {
            WarnOnUnknownIdentityProperty(context, path.Split('.')[0], "$identity", location);
        }

        return new(path, location);
    }

    static ContextExpressionSyntax ParseMappingContext(ParserContext context, string path, SourceLocation location)
    {
        var expression = new ContextExpressionSyntax(path, location);
        WarnOnUnknownContextPath(context, expression);
        return expression;
    }

    static ExpressionSyntax ParseMappingValue(ParserContext context, string text, SourceLocation location)
    {
        if (IsInlineStructuredValue(text))
        {
            return ParseInlineStructuredValue(context, text, location);
        }

        if (ParseLiteral(context, text, location) is { } literal)
        {
            return literal;
        }

        if (PathRegex().IsMatch(text))
        {
            return new PathExpressionSyntax(text, location);
        }

        HostLanguageFragments.Warn(context, text, location);
        return new RawExpressionSyntax(text, location);
    }

    static ExpressionSyntax ParseInlineStructuredValue(ParserContext context, string text, SourceLocation location)
    {
        // Screenplay has no JSON. The value is still read so the tree stays whole and printing it writes the block form.
        context.Error(DiagnosticCodes.InlineJsonValue, "Screenplay has no JSON values - write the object or list as an indented block: one 'member = value' line per member, one 'item' line per list element, and '<name> none' for an empty list", location);
        try
        {
            var expression = new StructuredValueParser(text, location, context).Parse();
            if (expression is ObjectExpressionSyntax or ListExpressionSyntax)
            {
                return expression;
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidStructuredNumber)
        {
            context.Error(DiagnosticCodes.InvalidStructuredValue, $"Invalid inline structured value: {exception.Message}", location);
            return new RawExpressionSyntax(text, location);
        }

        context.Error(DiagnosticCodes.InvalidStructuredValue, "Expected a JSON object or list value", location);
        return new RawExpressionSyntax(text, location);
    }

    static ExpressionSyntax? ParseMappingClock(ParserContext context, string text, SourceLocation location)
    {
        if (!text.StartsWith("today", StringComparison.Ordinal) && !text.StartsWith("now", StringComparison.Ordinal) && !text.StartsWith("date", StringComparison.Ordinal)) return null;
        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var position = 0;
        var parser = new ClockOperandParser(context, tokens, location);
        var clock = parser.TryParse(ref position);
        if (clock is null) return null;
        if (position == tokens.Length) return clock;

        context.Error(DiagnosticCodes.InvalidPropertyMapping, $"Invalid property mapping source '{text}'", location, DiagnosticArguments.Empty.With("text", DiagnosticArgument.Text(text)));
        return null;
    }

    /// <summary>
    /// Warns when a <c>$context.</c> path does not name something the command or query context carries.
    /// </summary>
    /// <remarks>
    /// The path is the declarative half of the same context a handler or performer compiles against, so a
    /// path outside it can never resolve at runtime. It stays a warning rather than an error - a runtime is
    /// free to expose more than the language names.
    /// </remarks>
    static void WarnOnUnknownContextPath(ParserContext context, ContextExpressionSyntax expression)
    {
        if (!ContextExpressionSyntax.KnownRoots.Contains(expression.Root))
        {
            context.Warning(
                DiagnosticCodes.UnknownContextPath,
                $"Unknown $context path '{expression.Path}' - expected one of {string.Join(", ", ContextExpressionSyntax.KnownRoots)}",
                expression.Location);
            return;
        }

        var segments = expression.Path.Split('.');
        if (segments.Length < 2)
        {
            return;
        }

        if (expression.Root == "causedBy" && !ContextExpressionSyntax.KnownCausedByProperties.Contains(segments[1]))
        {
            context.Warning(
                DiagnosticCodes.UnknownContextCausedByProperty,
                $"Unknown $context.causedBy property '{segments[1]}' - expected {string.Join(", ", ContextExpressionSyntax.KnownCausedByProperties)}",
                expression.Location);
        }

        // Anything under 'claims' is the name of a claim rather than a member, so only the segment naming
        // the member itself is checked against what the identity carries.
        if (expression.Root == "identity")
        {
            WarnOnUnknownIdentityProperty(context, segments[1], "$context.identity", expression.Location);
        }
    }

    static void WarnOnUnknownIdentityProperty(ParserContext context, string property, string root, SourceLocation location)
    {
        if (!ContextExpressionSyntax.KnownIdentityProperties.Contains(property))
        {
            context.Warning(
                DiagnosticCodes.UnknownContextIdentityProperty,
                $"Unknown {root} property '{property}' - expected {string.Join(", ", ContextExpressionSyntax.KnownIdentityProperties)}",
                location);
        }
    }
}
