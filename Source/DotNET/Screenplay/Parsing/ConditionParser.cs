// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Text;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses <c>produces when</c> conditions, such as <c>status == "sent" or status == "paid"</c>.
/// </summary>
internal static partial class ConditionParser
{
    static readonly LogicalConditionDiagnostics _diagnostics = new(
        DiagnosticCodes.UnexpectedTokenInCondition,
        DiagnosticCodes.UnclosedConditionGroup,
        "condition");

    static readonly LogicalConditionDiagnostics _requirementDiagnostics = _diagnostics with { IndentedMessage = true };

    /// <summary>
    /// Parses a condition.
    /// </summary>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    /// <param name="text">The condition text.</param>
    /// <param name="location">The <see cref="SourceLocation"/> of the condition.</param>
    /// <param name="strict">Whether to reject unsupported characters in a guarded action condition.</param>
    /// <returns>The parsed <see cref="ConditionSyntax"/>, or <c>null</c> when the condition is malformed.</returns>
    public static ConditionSyntax? Parse(ParserContext context, string text, SourceLocation location, bool strict = false) =>
        Parse(context, text, location, (strict, _diagnostics));

    internal static ConditionSyntax? ParseRequirement(ParserContext context, string text, SourceLocation location) =>
        Parse(context, text, location, (false, _requirementDiagnostics));

    internal static IEnumerable<string> Tokenize(Regex regex, string text)
    {
        for (var match = regex.Match(text); match.Success;)
        {
            // Exact numbers consume their delimiter instead of looking ahead; visit that delimiter again.
            var token = match.Groups["number"].Success ? match.Groups["number"] : match.Groups[0];
            yield return token.Value;
            match = regex.Match(text, token.Index + token.Length);
        }
    }

    internal static ConditionSyntax? ParseComparison(ParserContext context, IReadOnlyList<string> tokens, ref int position, SourceLocation location)
    {
        if (position >= tokens.Count)
        {
            context.Error(DiagnosticCodes.ExpectedCondition, "Expected a condition", location);
            return null;
        }

        var operands = new ClockOperandParser(context, tokens, location);
        var leftExpression = operands.TryParse(ref position);
        if (operands.Malformed) return null;
        var left = leftExpression is null ? tokens[position++] : ScreenplaySyntaxText.Expression(leftExpression);
        if (position >= tokens.Count || ParseOperator(tokens, position, out var width) is not { } comparison)
        {
            context.Error(DiagnosticCodes.ExpectedComparisonOperator, $"Expected a comparison operator after '{left}'", location);
            return null;
        }

        position += width;
        return operands.ParseRight(ref position) is { } right
            ? new ComparisonConditionSyntax(left, comparison, right, location) { LeftExpression = leftExpression }
            : null;
    }

    /// <summary>
    /// Reads the operator at a position, and how many tokens it spans.
    /// </summary>
    /// <param name="tokens">The tokens of the condition.</param>
    /// <param name="position">Where the operator starts.</param>
    /// <param name="width">How many tokens the operator spans.</param>
    /// <returns>The <see cref="ComparisonOperator"/>, or <c>null</c> when no operator is there.</returns>
    /// <remarks>
    /// The word operators are how a condition about text reads aloud - <c>starts with</c> is two words
    /// because that is the phrase, not because the grammar needed a separator. So an operator is not always
    /// one token, and the width says how far to step.
    /// </remarks>
    internal static ComparisonOperator? ParseOperator(IReadOnlyList<string> tokens, int position, out int width)
    {
        width = 1;
        if (tokens[position] == "starts" && position + 1 < tokens.Count && tokens[position + 1] == "with")
        {
            width = 2;
            return ComparisonOperator.StartsWith;
        }

        return tokens[position] switch
        {
            "==" => ComparisonOperator.Equal,
            "!=" => ComparisonOperator.NotEqual,
            ">" => ComparisonOperator.GreaterThan,
            ">=" => ComparisonOperator.GreaterThanOrEqual,
            "<" => ComparisonOperator.LessThan,
            "<=" => ComparisonOperator.LessThanOrEqual,
            "contains" => ComparisonOperator.Contains,
            _ => null
        };
    }

    static ConditionSyntax? Parse(ParserContext context, string text, SourceLocation location, (bool Strict, LogicalConditionDiagnostics Diagnostics) options)
    {
        var regex = (context.SourceOptions.NumericMode, options.Strict) switch
        {
            (NumericMode.Exact, true) => ExactGuardTokenRegex(),
            (NumericMode.Exact, false) => ExactTokenRegex(),
            _ => TokenRegex()
        };
        if (options.Strict && WhitespaceRegex().Replace(regex.Replace(text, string.Empty), string.Empty) is { Length: > 0 } unsupported)
        {
            context.Error(DiagnosticCodes.UnsupportedActionConditionOperand, $"Guarded action conditions contain unsupported character '{unsupported[0]}'", location);
            return null;
        }

        return LogicalConditionParser.Parse<ConditionSyntax>(
            context,
            [.. Tokenize(regex, text)],
            location,
            ParseComparison,
            static (left, @operator, right, location) => new LogicalConditionSyntax(left, @operator, right, location),
            options.Diagnostics);
    }

    [GeneratedRegex("\"" + StringLiteral.BodyPattern + "\"|==|!=|>=|<=|>|<|\\(|\\)|(?<number>-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)(?:$|[\\s()])|[\\w.$-]+", RegexOptions.NonBacktracking)]
    private static partial Regex ExactGuardTokenRegex();

    [GeneratedRegex("\"" + StringLiteral.BodyPattern + "\"|==|!=|>=|<=|>|<|\\(|\\)|(?<number>-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)(?:$|[\\s()])|[\\w.$-]+|[^\\s]", RegexOptions.NonBacktracking)]
    private static partial Regex ExactTokenRegex();

    [GeneratedRegex(@"\s", RegexOptions.NonBacktracking)]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex("\"" + StringLiteral.BodyPattern + "\"|==|!=|>=|<=|>|<|\\(|\\)|\\+|[\\w.$-]+", RegexOptions.NonBacktracking)]
    private static partial Regex TokenRegex();
}
