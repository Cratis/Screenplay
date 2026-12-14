// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

internal static partial class ExpressionParser
{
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
        _ when IsQuotedLiteral(text) => new(StringLiteral.Unescape(text[1..^1]), location),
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

    internal static ExpressionSyntax ParseIdentityQueryKey(ParserContext context, string text, SourceLocation location)
    {
        text = text.Trim();

        // Keep the legacy grammar, but never send an identity query key through floating point.
        if (context.SourceOptions.NumericMode != NumericMode.Legacy || !NumberRegex().IsMatch(text))
        {
            return ParseMappingSource(context, text, location);
        }

        return ExactNumber.TryParse(text, out var number)
            ? new LiteralExpressionSyntax(number, location)
            : new RawExpressionSyntax(text, location);
    }

    static bool IsQuotedLiteral(string text) => text.Length >= 2 && (text[0] is '"' or '\'') && text[^1] == text[0];

    [GeneratedRegex(@"^-?\d+(\.\d+)?$", RegexOptions.NonBacktracking)]
    private static partial Regex NumberRegex();
}
