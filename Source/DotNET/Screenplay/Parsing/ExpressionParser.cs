// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses value expressions - both the host language mapping sources and the projection sub-language expressions.
/// </summary>
internal static partial class ExpressionParser
{
    const string CausedByMember = "causedBy";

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

        var structured = text.StartsWith("literal ", StringComparison.Ordinal) ? text["literal ".Length..].Trim() : text;
        if (context.SourceOptions.NumericMode == NumericMode.Exact && (structured.StartsWith('{') || structured.StartsWith('[')))
        {
            return ParseMappingSource(context, structured, location);
        }

        if (text.StartsWith("literal ", StringComparison.Ordinal))
        {
            var literal = ParseLiteral(context, text["literal ".Length..].Trim(), location);
            if (literal is null)
            {
                context.Error(DiagnosticCodes.ExpectedLiteralValue, $"Expected a literal value after 'literal', got '{text["literal ".Length..].Trim()}'", location);
                return new RawExpressionSyntax(text, location);
            }

            return literal;
        }

        if (text == "$refusal" || text.StartsWith("$refusal.", StringComparison.Ordinal))
        {
            return new RefusalExpressionSyntax(text == "$refusal" ? string.Empty : text["$refusal.".Length..], location);
        }

        if (TryParseInvocationValue(text, location) is { } invocationValue)
        {
            return invocationValue;
        }

        if (text == "$eventSourceId")
        {
            return new EventSourceIdExpressionSyntax(location);
        }

        if (text.StartsWith("$eventContext.", StringComparison.Ordinal))
        {
            var path = text["$eventContext.".Length..];
            EventContextPathValidator.Validate(context, path, location);
            return new EventContextExpressionSyntax(path, location);
        }

        if (text == "$causedBy")
        {
            return new CausedByExpressionSyntax(null, location);
        }

        if (text.StartsWith("$causedBy.", StringComparison.Ordinal))
        {
            // The short form reads the same identity as $eventContext.causedBy, so it admits what the catalog lists below it.
            var property = text["$causedBy.".Length..];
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

            return new CausedByExpressionSyntax(property, location);
        }

        if (ParseLiteral(context, text, location) is { } value)
        {
            return value;
        }

        if (PathRegex().IsMatch(text))
        {
            return new PathExpressionSyntax(text.Replace("@", string.Empty, StringComparison.Ordinal), location);
        }

        context.Error(DiagnosticCodes.InvalidExpression, $"Invalid expression '{text}'", location);
        return new RawExpressionSyntax(text, location);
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

        if (text == "$refusal" || text.StartsWith("$refusal.", StringComparison.Ordinal))
        {
            return new RefusalExpressionSyntax(text == "$refusal" ? string.Empty : text["$refusal.".Length..], location);
        }

        if (TryParseInvocationValue(text, location) is { } invocationValue)
        {
            return invocationValue;
        }

        if (text == "$eventSourceId" || text == "$eventContext.eventSourceId")
        {
            return ParseProjectionExpression(context, text, location);
        }

        if (text == "$identity" || text == "$identity.")
        {
            context.Error(DiagnosticCodes.InvalidExpression, $"Invalid expression '{text}'", location);
            return new RawExpressionSyntax(text, location);
        }

        if (text.StartsWith("$identity.", StringComparison.Ordinal))
        {
            var path = text["$identity.".Length..];
            if (!context.DeferIdentityValidation) WarnOnUnknownIdentityProperty(context, path.Split('.')[0], "$identity", location);
            return new IdentityExpressionSyntax(path, location);
        }

        if (text.StartsWith("$context.", StringComparison.Ordinal))
        {
            var expression = new ContextExpressionSyntax(text["$context.".Length..], location);
            WarnOnUnknownContextPath(context, expression);
            return expression;
        }

        if (text.StartsWith("$env.", StringComparison.Ordinal))
        {
            return new EnvironmentExpressionSyntax(text["$env.".Length..], location);
        }

        if (text.StartsWith("$strings.", StringComparison.Ordinal))
        {
            return new StringsExpressionSyntax(text["$strings.".Length..], location);
        }

        if (text.StartsWith("$.", StringComparison.Ordinal))
        {
            return new SourceItemExpressionSyntax(text["$.".Length..], location);
        }

        if (text.StartsWith('{') || text.StartsWith('['))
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

        if (ParseLiteral(context, text, location) is { } literal)
        {
            return literal;
        }

        if (PathRegex().IsMatch(text))
        {
            return new PathExpressionSyntax(text, location);
        }

        return new RawExpressionSyntax(text, location);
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
            ?? ParseMappingSource(context, text, text.StartsWith('{') || text.StartsWith('[') ? start : line.Location);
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
        var literalPrefix = text.StartsWith("literal ", StringComparison.Ordinal) ? text.Length - text["literal ".Length..].TrimStart().Length : 0;
        var structured = text[literalPrefix..].StartsWith('{') || text[literalPrefix..].StartsWith('[');
        var sourceStart = line.LocationAt(source.Index + (source.Value.Length - source.Value.TrimStart().Length) + literalPrefix);
        var expression = ParseProjectionExpression(context, text, structured && context.SourceOptions.NumericMode == NumericMode.Exact ? sourceStart : line.Location);
        if (expression is LiteralExpressionSyntax literal)
        {
            // 'literal ' is projection syntax, not part of the raw literal value.
            var prefix = text.StartsWith("literal ", StringComparison.Ordinal) ? text.Length - text["literal ".Length..].TrimStart().Length : 0;
            var offset = source.Index + (source.Value.Length - source.Value.TrimStart().Length) + prefix;
            expression = literal with { RawLocation = line.LocationAt(offset), RawLength = text.Length - prefix };
        }

        return expression;
    }

    /// <summary>
    /// Parses a literal value - a string, number, boolean or null.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    /// <param name="location">The <see cref="SourceLocation"/> of the literal.</param>
    /// <returns>The parsed <see cref="LiteralExpressionSyntax"/>, or <c>null</c> when the text is not a literal.</returns>
    public static LiteralExpressionSyntax? ParseLiteral(string text, SourceLocation location) => text switch
    {
        "true" => new(true, location),
        "false" => new(false, location),
        "null" => new(null, location),
        _ when text.Length >= 2 && text.StartsWith('"') && text.EndsWith('"') => new(StringLiteral.Unescape(text[1..^1]), location),
        _ when text.Length >= 2 && text.StartsWith('\'') && text.EndsWith('\'') => new(StringLiteral.Unescape(text[1..^1]), location),
        _ when NumberRegex().IsMatch(text) => new(double.Parse(text, CultureInfo.InvariantCulture), location),
        _ => null
    };

    internal static ExpressionSyntax? ParseLiteral(ParserContext context, string text, SourceLocation location)
    {
        if (context.SourceOptions.NumericMode == NumericMode.Legacy) return ParseLiteral(text, location);
        if (!ExactNumber.IsToken(text))
        {
            // Preserve strings and booleans, but never enter the Legacy numeric conversion branch.
            return text.Length > 0 && (text[0] is '\"' or '\'' || text == "true" || text == "false" || text == "null") ? ParseLiteral(text, location) : null;
        }

        if (ExactNumber.TryParse(text, out var exact)) return new LiteralExpressionSyntax(exact, location) { RawLocation = location, RawLength = text.Length };
        context.Error(DiagnosticCodes.InexactNumericLiteral, "Numeric literal is not exactly representable in the bounded Decimal domain.", location);
        return new RawExpressionSyntax(text, location);
    }

    /// <summary>
    /// Warns when a <c>$context.</c> path does not name something the command or query context carries.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report the diagnostic to.</param>
    /// <param name="text"></param>
    /// <param name="location"></param>
    /// <param name="expression">The <see cref="ContextExpressionSyntax"/> to check.</param>
    /// <remarks>
    /// The path is the declarative half of the same context a handler or performer compiles against, so a
    /// path outside it can never resolve at runtime. It stays a warning rather than an error - a runtime is
    /// free to expose more than the language names.
    /// </remarks>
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

    static TemplateExpressionSyntax ParseTemplate(ParserContext context, string text, SourceLocation location, bool projectionTemplate)
    {
        var parts = new List<TemplatePartSyntax>();
        if (!text.EndsWith('`') || text.Length < 2)
        {
            context.Error(DiagnosticCodes.UnterminatedTemplateExpression, "Unterminated template expression - expected a closing backtick", location);
            return new(parts, location);
        }

        var inner = text[1..^1];
        var textStart = 0;
        for (var i = 0; i < inner.Length; i++)
        {
            if (inner[i] == '$' && i + 1 < inner.Length && inner[i + 1] == '{')
            {
                if (i > textStart)
                {
                    parts.Add(new TemplateTextSyntax(inner[textStart..i], location));
                }

                var end = inner.IndexOf('}', i);
                var operand = inner[(i + 2)..(end == -1 ? inner.Length : end)];
                if (projectionTemplate && ((i > 0 && inner[i - 1] == '\\') || operand.Contains("${", StringComparison.Ordinal) ||
                    (end == -1 && string.IsNullOrWhiteSpace(operand))))
                {
                    context.Error(DiagnosticCodes.LiteralTemplateInterpolationOpener, "A template cannot contain a literal '${' or escape a hole with a backslash. Use a plain string or read the literal text from a source property.", location);
                    return new(parts, location);
                }

                if (end == -1)
                {
                    context.Error(DiagnosticCodes.UnterminatedInterpolation, "Unterminated ${...} interpolation in template expression", location);
                    return new(parts, location);
                }

                var expression = ParseProjectionExpression(context, operand, location, projectionTemplate);
                if (projectionTemplate && expression is EventContextExpressionSyntax eventContext &&
                    EventContextCatalog.Resolve(eventContext.Path) is { IsKnown: true, Member.Type: var type } &&
                    string.Equals(type, "DateTimeOffset", StringComparison.Ordinal))
                {
                    ProjectionTemplateValidator.ReportDateTime(context, location);
                }

                parts.Add(new TemplateInterpolationSyntax(expression, location));
                i = end;
                textStart = end + 1;
            }
        }

        if (textStart < inner.Length)
        {
            parts.Add(new TemplateTextSyntax(inner[textStart..], location));
        }

        return new(parts, location);
    }

    [GeneratedRegex(@"^@?[A-Za-z_]\w*(\.@?[A-Za-z_$]\w*)*$", RegexOptions.NonBacktracking)]
    private static partial Regex PathRegex();

    [GeneratedRegex(@"^-?\d+(\.\d+)?$", RegexOptions.NonBacktracking)]
    private static partial Regex NumberRegex();
}
