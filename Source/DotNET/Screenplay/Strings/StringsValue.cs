// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Reads the value of a string into its ordered <see cref="StringsPart">parts</see>.
/// </summary>
/// <remarks>
/// A value supports simple, plural, select, and selectordinal arguments from ICU MessageFormat 1.
/// Argument names and numbers (0 to 32767 without leading zeros) may be padded by ICU pattern white
/// space other than the direction marks. Two apostrophes are one literal apostrophe. An apostrophe
/// directly before <c>{</c>, <c>}</c>, or <c>#</c> where it denotes a plural number starts literal text
/// that runs to the next single apostrophe, or to the end of the value when there is none. Any other
/// apostrophe is literal, except directly before <c>&lt;</c> or <c>&gt;</c>, which is refused because ICU
/// and the formatter Arc uses read it differently.
/// </remarks>
public static class StringsValue
{
    const char Apostrophe = '\'';
    const int MaximumArgumentNumber = 32767;

    // ICU Pattern_White_Space without the left-to-right and right-to-left marks (U+200E, U+200F), which the
    // formatter Arc uses reads as part of the name; other spaces, such as a no-break space, are not skipped.
    static readonly char[] _patternWhiteSpace = ['\t', '\n', '\v', '\f', '\r', ' ', '\u0085', '\u2028', '\u2029'];
    static readonly HashSet<string> _pluralSelectors = new(StringComparer.Ordinal) { "zero", "one", "two", "few", "many", "other" };

    /// <summary>
    /// Parses a value into its parts, in the order they appear.
    /// </summary>
    /// <param name="value">The value to parse.</param>
    /// <returns>The parts of the value; adjacent literal text is one part.</returns>
    /// <exception cref="InvalidStringsValue">The value has unbalanced braces, an invalid argument, or an apostrophe directly before an angle bracket.</exception>
    public static IReadOnlyList<StringsPart> Parse(string value)
    {
        var index = 0;
        return ReadMessage(value, ref index);
    }

    /// <summary>
    /// Gets the distinct argument names, including choice arguments and arguments in all their branches.
    /// </summary>
    /// <param name="parts">The parsed parts of the value.</param>
    /// <returns>The names for comparison with the corresponding value in another locale.</returns>
    public static IReadOnlySet<string> GetPlaceholderNames(IReadOnlyList<StringsPart> parts)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<StringsPart>(parts);
        while (pending.TryPop(out var part))
        {
            if (part is StringsPlaceholder placeholder)
            {
                names.Add(placeholder.Name);
            }
            else if (part is StringsChoice choice)
            {
                names.Add(choice.Name);
                foreach (var branchPart in choice.Branches.Values.SelectMany(branch => branch))
                {
                    pending.Push(branchPart);
                }
            }
        }

        return names;
    }

    static List<StringsPart> ReadMessage(string value, ref int index, int? openingBrace = null, bool plural = false)
    {
        var parts = new List<StringsPart>();
        var text = new StringBuilder();
        while (index < value.Length)
        {
            switch (value[index])
            {
                case Apostrophe:
                    index = ReadApostrophe(value, index, text, plural);
                    break;
                case '{':
                    Flush(parts, text);
                    parts.Add(ReadArgument(value, ref index));
                    break;
                case '}' when openingBrace.HasValue:
                    index++;
                    Flush(parts, text);
                    return parts;
                case '}':
                    throw new InvalidStringsValue(value, index, "'}' has no matching '{'");
                case '#' when plural:
                    Flush(parts, text);
                    parts.Add(new StringsPluralNumber());
                    index++;
                    break;
                default:
                    text.Append(value[index++]);
                    break;
            }
        }

        if (openingBrace is int open)
        {
            throw new InvalidStringsValue(value, open, "'{' has no matching '}'");
        }

        Flush(parts, text);
        return parts;
    }

    static int ReadApostrophe(string value, int index, StringBuilder text, bool plural)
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

        if (!(next is '{' or '}' || (plural && next == '#')))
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

    static StringsPart ReadArgument(string value, ref int index)
    {
        var open = index++;
        var name = ReadToken(value, ref index);
        if (!IsName(name) || index == value.Length)
        {
            throw InvalidPlaceholder(value, open);
        }

        if (value[index] == '}')
        {
            index++;
            return new StringsPlaceholder(name);
        }

        if (value[index] == ',' && ReadChoiceKind(value, ref index) is StringsChoiceKind kind)
        {
            return ReadChoice(value, ref index, open, name, kind);
        }

        throw InvalidPlaceholder(value, open);
    }

    static StringsChoiceKind? ReadChoiceKind(string value, ref int index)
    {
        index++;
        var token = ReadToken(value, ref index);
        if (index == value.Length || value[index] != ',')
        {
            return null;
        }

        index++;
        return token switch
        {
            "plural" => StringsChoiceKind.Plural,
            "select" => StringsChoiceKind.Select,
            "selectordinal" => StringsChoiceKind.SelectOrdinal,
            _ => null
        };
    }

    static InvalidStringsValue InvalidPlaceholder(string value, int open)
    {
        // Keep the original failure and position for unsupported argument forms and malformed simple placeholders.
        var close = value.IndexOf('}', open + 1);
        return close < 0
            ? new InvalidStringsValue(value, open, "'{' has no matching '}'")
            : new InvalidStringsValue(value, open, $"'{value[open..(close + 1)]}' is not a placeholder; a placeholder is a single name such as '{{number}}', or a number from 0 to {MaximumArgumentNumber} without leading zeros");
    }

    static StringsChoice ReadChoice(string value, ref int index, int open, string name, StringsChoiceKind kind)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new InvalidStringsValue(value, open, "arguments are nested too deeply");
        }

        var branches = new Dictionary<string, IReadOnlyList<StringsPart>>(StringComparer.Ordinal);
        SkipWhiteSpace(value, ref index);
        while (index < value.Length && value[index] != '}')
        {
            ReadBranch(value, ref index, kind != StringsChoiceKind.Select, branches);
            SkipWhiteSpace(value, ref index);
        }

        if (index == value.Length)
        {
            throw new InvalidStringsValue(value, open, "'{' has no matching '}'");
        }

        if (!branches.ContainsKey("other"))
        {
            throw new InvalidStringsValue(value, open, "a choice argument requires an 'other' branch");
        }

        index++;
        return new StringsChoice(name, kind, branches);
    }

    static void ReadBranch(string value, ref int index, bool plural, Dictionary<string, IReadOnlyList<StringsPart>> branches)
    {
        var start = index;
        var selector = ReadToken(value, ref index);
        if (plural && selector.StartsWith("offset:", StringComparison.Ordinal))
        {
            throw new InvalidStringsValue(value, start, "a plural offset is not supported");
        }

        if (!IsSelector(selector, plural))
        {
            throw new InvalidStringsValue(value, start, $"'{selector}' is not a valid selector");
        }

        if (index == value.Length || value[index] != '{')
        {
            throw new InvalidStringsValue(value, start, $"the '{selector}' selector requires a message in braces");
        }

        if (branches.ContainsKey(selector))
        {
            throw new InvalidStringsValue(value, start, $"the '{selector}' selector is repeated");
        }

        var open = index++;
        branches.Add(selector, ReadMessage(value, ref index, open, plural));
    }

    static bool IsSelector(string selector, bool plural) => plural
        ? _pluralSelectors.Contains(selector) || IsExplicitNumber(selector)
        : selector.Length > 0 && selector.All(IsNameCharacter);

    static bool IsExplicitNumber(string selector)
    {
        if (!selector.StartsWith('='))
        {
            return false;
        }

        // One spelling per number keeps duplicate detection exact: no leading zeros and no negative zero.
        var negative = selector.StartsWith("=-", StringComparison.Ordinal);
        var digits = selector[(negative ? 2 : 1)..];
        return digits.Length > 0 &&
            digits.All(char.IsAsciiDigit) &&
            (digits == "0" ? !negative : digits[0] != '0');
    }

    static string ReadToken(string value, ref int index)
    {
        SkipWhiteSpace(value, ref index);
        var start = index;
        while (index < value.Length && value[index] is not ('{' or '}' or ',') && !_patternWhiteSpace.Contains(value[index]))
        {
            index++;
        }

        var token = value[start..index];
        SkipWhiteSpace(value, ref index);
        return token;
    }

    static void SkipWhiteSpace(string value, ref int index)
    {
        while (index < value.Length && _patternWhiteSpace.Contains(value[index]))
        {
            index++;
        }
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
