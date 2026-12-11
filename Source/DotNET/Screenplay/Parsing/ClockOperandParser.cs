// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Parses clock offsets and <c>date of</c> in conditions (decisions 0106/0107).
/// Bare <c>today</c> and <c>now</c> stay ordinary paths, preserving property names.
/// </summary>
/// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
/// <param name="tokens">The condition tokens.</param>
/// <param name="location">The <see cref="SourceLocation"/> of the condition.</param>
/// <param name="skippedTokenBefore">The first unsupported token skipped before a legacy offset token, if any.</param>
internal sealed class ClockOperandParser(ParserContext context, IReadOnlyList<string> tokens, SourceLocation location, Func<int, string?>? skippedTokenBefore = null)
{
    static readonly string[] _units = ["day", "days", "hour", "hours", "minute", "minutes"];

    int _position;

    internal bool Malformed { get; private set; }

    internal IReadOnlyList<string> Tokens => tokens;

    bool HasMore => _position < tokens.Count;

    string Current => tokens[_position];

    bool NextIsSign => _position + 1 < tokens.Count && IsSign(tokens[_position + 1]);

    string OffsetToken => skippedTokenBefore?.Invoke(_position) ?? (HasMore ? Current : string.Empty);

    internal string? SkippedTokenBefore(int position) => skippedTokenBefore?.Invoke(position);

    internal ExpressionSyntax? TryParse(ref int position)
    {
        _position = position;
        Malformed = false;
        var parsed = ParseClockOperand();
        if (parsed is not null || Malformed) position = _position;
        return parsed;
    }

    internal ExpressionSyntax? ParseRight(ref int position)
    {
        if (position >= tokens.Count)
        {
            context.Error(DiagnosticCodes.ExpectedComparisonValue, "Expected a value to compare against", location);
            return null;
        }

        var right = TryParse(ref position);
        return Malformed ? null : right ?? ExpressionParser.ParseMappingSource(context, tokens[position++], location);
    }

    static bool IsSign(string token) => (token.StartsWith('+') || token.StartsWith('-')) && (token.Length == 1 || char.IsAsciiDigit(token[1]));

    static bool IsAmount(string text, out int amount)
    {
        amount = 0;
        return text.Length > 0 && text.All(char.IsAsciiDigit) && int.TryParse(text, out amount);
    }

    static bool IsAmountPath(string text)
    {
        var parts = text.Split('.');
        return parts.Length <= 2 && parts.All(part => part.Length > 0 &&
            (char.IsAsciiLetter(part[0]) || part[0] == '_') && part.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'));
    }

    ExpressionSyntax? ParseClockOperand()
    {
        if (StartsDateOf()) return ParseDateOf();
        return StartsOffset() ? ParseOffset() : null;
    }

    bool StartsDateOf() => _position + 1 < tokens.Count && tokens[_position] == "date" && tokens[_position + 1] == "of";

    bool StartsOffset() => HasMore && (Current == "today" || Current == "now") && NextIsSign;

    string ReadAmountText(string sign)
    {
        if (sign.Length > 1) return sign[1..];
        var token = OffsetToken;
        if (HasMore) _position++;
        return token;
    }

    DateOfExpressionSyntax? ParseDateOf()
    {
        _position += 2;
        if (!HasMore)
        {
            Malformed = true;
            context.Error(DiagnosticCodes.ExpectedComparisonValue, "Expected an operand after 'date of'", location);
            return null;
        }

        var operand = StartsOffset() ? ParseOffset() : ExpressionParser.ParseMappingSource(context, tokens[_position++], location);
        return operand is null ? null : new DateOfExpressionSyntax(operand, location);
    }

    ClockOffsetExpressionSyntax? ParseOffset()
    {
        var clock = tokens[_position++];
        var sign = tokens[_position++];
        Malformed = true;
        var amountText = skippedTokenBefore?.Invoke(_position - 1) ?? ReadAmountText(sign);
        var literal = IsAmount(amountText, out var amount);
        if (!literal && !IsAmountPath(amountText)) return RefuseOffset(clock, sign[0], amountText);

        var unit = OffsetToken;
        if (!_units.Contains(unit)) return RefuseOffset(clock, sign[0], unit);

        _position++;
        Malformed = false;
        var magnitude = literal ? amount : 1;
        return new ClockOffsetExpressionSyntax(clock, sign[0] == '-' ? -magnitude : magnitude, unit, location)
        {
            AmountPath = literal ? null : amountText
        };
    }

    ClockOffsetExpressionSyntax? RefuseOffset(string clock, char sign, string unexpected)
    {
        context.Error(DiagnosticCodes.UnexpectedTokenInCondition, $"Expected a whole number, a command property or a read value, then minutes, hours or days after '{clock} {sign}', got '{unexpected}'.", location);
        return null;
    }
}
