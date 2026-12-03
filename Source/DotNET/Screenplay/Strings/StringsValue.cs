// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Reads the value of a string into its ordered <see cref="StringsPart">parts</see>.
/// </summary>
/// <remarks>
/// A value follows the apostrophe quoting of ICU MessageFormat 1: <c>{name}</c> is a placeholder, two
/// apostrophes are one literal apostrophe, and an apostrophe directly before <c>{</c> or <c>}</c> starts
/// literal text that runs to the next single apostrophe, or to the end of the value when there is none.
/// Any other apostrophe is literal, except directly before <c>&lt;</c> or <c>&gt;</c>, which is refused
/// because ICU and the formatter Arc uses read it differently. A placeholder is a name, or a number
/// from 0 to 32767 without leading zeros, padded around the name only by ICU pattern white space other than the direction marks. A value is therefore
/// already a valid message, with the same meaning, for consumers that format with ICU MessageFormat 1.
/// </remarks>
public static class StringsValue
{
    const char Apostrophe = '\'';
    const int MaximumArgumentNumber = 32767;

    // ICU Pattern_White_Space without the left-to-right and right-to-left marks (U+200E, U+200F), which the
    // formatter Arc uses reads as part of the name; other spaces, such as a no-break space, are not skipped.
    static readonly char[] _patternWhiteSpace = ['\t', '\n', '\v', '\f', '\r', ' ', '\u0085', '\u2028', '\u2029'];

    /// <summary>
    /// Parses a value into its parts, in the order they appear.
    /// </summary>
    /// <param name="value">The value to parse.</param>
    /// <returns>The parts of the value; adjacent literal text is one part.</returns>
    /// <exception cref="InvalidStringsValue">A brace is unbalanced, a placeholder is not a single name or number, or an apostrophe is directly before an angle bracket.</exception>
    public static IReadOnlyList<StringsPart> Parse(string value)
    {
        var parts = new List<StringsPart>();
        var text = new StringBuilder();
        var index = 0;
        while (index < value.Length)
        {
            var character = value[index];
            if (character == Apostrophe)
            {
                index = ReadApostrophe(value, index, text);
            }
            else if (character == '{')
            {
                Flush(parts, text);
                index = ReadPlaceholder(value, index, parts);
            }
            else if (character == '}')
            {
                throw new InvalidStringsValue(value, index, "'}' has no matching '{'");
            }
            else
            {
                text.Append(character);
                index++;
            }
        }

        Flush(parts, text);
        return parts;
    }

    static int ReadApostrophe(string value, int index, StringBuilder text)
    {
        var next = index + 1 < value.Length ? value[index + 1] : '\0';
        if (next == Apostrophe)
        {
            text.Append(Apostrophe);
            return index + 2;
        }

        if (next is '<' or '>')
        {
            throw new InvalidStringsValue(value, index, $"an apostrophe directly before '{next}' is read differently by different formatters; write two apostrophes for a literal apostrophe");
        }

        if (next is not ('{' or '}'))
        {
            text.Append(Apostrophe);
            return index + 1;
        }

        return ReadQuotedText(value, index + 1, text);
    }

    static int ReadQuotedText(string value, int index, StringBuilder text)
    {
        while (index < value.Length)
        {
            if (value[index] != Apostrophe)
            {
                text.Append(value[index++]);
            }
            else if (index + 1 < value.Length && value[index + 1] == Apostrophe)
            {
                text.Append(Apostrophe);
                index += 2;
            }
            else
            {
                return index + 1;
            }
        }

        return index;
    }

    static int ReadPlaceholder(string value, int open, List<StringsPart> parts)
    {
        var close = value.IndexOf('}', open + 1);
        if (close < 0)
        {
            throw new InvalidStringsValue(value, open, "'{' has no matching '}'");
        }

        var name = value[(open + 1)..close].Trim(_patternWhiteSpace);
        if (!IsName(name))
        {
            throw new InvalidStringsValue(value, open, $"'{value[open..(close + 1)]}' is not a placeholder; a placeholder is a single name such as '{{number}}', or a number from 0 to {MaximumArgumentNumber} without leading zeros");
        }

        parts.Add(new StringsPlaceholder(name));
        return close + 1;
    }

    static bool IsName(string name) =>
        name.Length > 0 && name.All(IsNameCharacter) && (!name.All(char.IsAsciiDigit) || IsArgumentNumber(name));

    static bool IsArgumentNumber(string digits) =>
        (digits == "0" || digits[0] != '0') && digits.Length <= 5 && int.Parse(digits, System.Globalization.CultureInfo.InvariantCulture) <= MaximumArgumentNumber;

    static bool IsNameCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character == '_';

    static void Flush(List<StringsPart> parts, StringBuilder text)
    {
        if (text.Length == 0)
        {
            return;
        }

        parts.Add(new StringsText(text.ToString()));
        text.Clear();
    }
}
