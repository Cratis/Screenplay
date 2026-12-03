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
/// Any other apostrophe is literal. A value is therefore already a valid message for a consumer that
/// formats with ICU MessageFormat 1.
/// </remarks>
public static class StringsValue
{
    const char Apostrophe = '\'';

    /// <summary>
    /// Parses a value into its parts, in the order they appear.
    /// </summary>
    /// <param name="value">The value to parse.</param>
    /// <returns>The parts of the value; adjacent literal text is one part.</returns>
    /// <exception cref="InvalidStringsValue">A brace is unbalanced, or a placeholder is not a single name.</exception>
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

        var name = value[(open + 1)..close].Trim();
        if (!IsName(name))
        {
            throw new InvalidStringsValue(value, open, $"'{value[open..(close + 1)]}' is not a placeholder; a placeholder is a single name such as '{{number}}'");
        }

        parts.Add(new StringsPlaceholder(name));
        return close + 1;
    }

    static bool IsName(string name) => name.Length > 0 && name.All(IsNameCharacter);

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
