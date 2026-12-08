// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.RegularExpressions;

namespace Cratis.Screenplay.Strings;

/// <summary>
/// Represents the content of a <c>.strings</c> file - localized strings keyed by dotted paths.
/// </summary>
/// <remarks>
/// The format is line based: <c>&lt;key.path&gt; = "&lt;value&gt;"</c> assignments with <c>//</c> comments
/// and blank lines allowed between them. Values are standard double-quoted strings and keep
/// <c>{placeholder}</c> tokens verbatim for the consumer to substitute.
/// </remarks>
/// <param name="entries">The <see cref="StringsEntry">entries</see> of the file.</param>
public partial class StringsFile(IEnumerable<StringsEntry> entries)
{
    StringsFile(StringsLine[] lines)
        : this(lines.OfType<StringsEntry>()) => Lines = lines;

    /// <summary>
    /// Gets the <see cref="StringsEntry">entries</see> of the file, in declaration order.
    /// </summary>
    public IEnumerable<StringsEntry> Entries { get; } = [.. entries];

    /// <summary>
    /// Gets the entries, comments and blank lines in source order.
    /// </summary>
    public IEnumerable<StringsLine> Lines => field ?? Entries;

    /// <summary>
    /// Creates a strings file from entries, comments and blank lines in source order.
    /// </summary>
    /// <param name="lines">The lines of the file.</param>
    /// <returns>The <see cref="StringsFile"/> with those lines.</returns>
    public static StringsFile FromLines(IEnumerable<StringsLine> lines) => new(lines.ToArray());

    /// <summary>
    /// Parses the content of a <c>.strings</c> file, keeping comments and blank lines in order.
    /// </summary>
    /// <param name="content">The content to parse.</param>
    /// <returns>The parsed <see cref="StringsFile"/>.</returns>
    /// <exception cref="InvalidStringsLine">A line is not a comment, blank or a valid string assignment.</exception>
    public static StringsFile Parse(string content) => FromLines(Scan(content)
        .Select(line => line.Line ?? throw new InvalidStringsLine(line.Number, line.Text)));

    /// <summary>
    /// Writes assignments aligned on the longest key, keeping comments and their blank-line grouping.
    /// Files without comments retain the compact assignment-only output.
    /// </summary>
    /// <returns>The written content.</returns>
    public string Write()
    {
        var width = Entries.Any() ? Entries.Max(entry => entry.Key.Length) : 0;
        var keepGrouping = Lines.Any(line => line is StringsComment);
        var builder = new StringBuilder();
        var pendingBlank = false;
        foreach (var line in Lines)
        {
            if (line is StringsBlankLine)
            {
                pendingBlank = keepGrouping && builder.Length != 0;
                continue;
            }

            if (pendingBlank)
            {
                builder.Append('\n');
                pendingBlank = false;
            }

            switch (line)
            {
                case StringsEntry entry:
                    builder.Append(entry.Key.PadRight(width)).Append(" = \"").Append(entry.Value).Append("\"\n");
                    break;
                case StringsComment comment:
                    builder.Append("//").Append(comment.Text).Append('\n');
                    break;
            }
        }

        return builder.ToString();
    }

    internal static IEnumerable<(int Number, string Raw, string Text, StringsLine? Line, int ValueColumn)> Scan(string content)
    {
        var lines = content.Split('\n');
        var count = lines[^1].Length == 0 ? lines.Length - 1 : lines.Length;
        for (var index = 0; index < count; index++)
        {
            var raw = lines[index];
            var leftTrimmed = raw.TrimStart();
            var text = leftTrimmed.TrimEnd();
            if (text.Length == 0)
            {
                yield return (index + 1, raw, text, new StringsBlankLine(), 0);
            }
            else if (text.StartsWith("//", StringComparison.Ordinal))
            {
                yield return (index + 1, raw, text, new StringsComment(text[2..].Replace("\r", string.Empty, StringComparison.Ordinal)), 0);
            }
            else
            {
                var match = EntryRegex().Match(text);
                yield return match.Success
                    ? (index + 1, raw, text, new StringsEntry(match.Groups[1].Value, match.Groups[2].Value), raw.Length - leftTrimmed.Length + match.Groups[2].Index + 1)
                    : (index + 1, raw, text, null, 0);
            }
        }
    }

    [GeneratedRegex(@"^([A-Za-z_]\w*(?:\.\w+)*)\s*=\s*""([^""]*)""$", RegexOptions.NonBacktracking)]
    private static partial Regex EntryRegex();
}
