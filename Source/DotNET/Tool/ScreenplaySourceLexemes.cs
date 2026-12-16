// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using Cratis.Screenplay.Parsing;

namespace Cratis.Screenplay.Tool;

/// <summary>
/// The formatter's conservative lexical view of the line-based parser. Unseparated text is kept
/// together; quoted literals, comments and fence bodies are opaque, including their internal whitespace.
/// </summary>
internal static class ScreenplaySourceLexemes
{
    internal static bool SameTokens(string before, string after) =>
        Tokens(before).SequenceEqual(Tokens(after), StringComparer.Ordinal);

    internal static IEnumerable<(SourceLine Line, bool InFence)> Lines(string source)
    {
        var inFence = false;
        foreach (var line in SourceLineSplitter.Split(source))
        {
            var opening = !inFence && line.Content.StartsWith("```", StringComparison.Ordinal);
            yield return (line, inFence || opening);
            if (opening) inFence = true;
            else if (CodeBlockParser.IsClosingFence(line)) inFence = false;
        }
    }

    // A whitespace-delimited lexeme is deliberately stricter than a language token: the
    // formatter cannot introduce or remove a boundary inside an unseparated sequence.
    internal static IEnumerable<Span> Spans(string content)
    {
        var index = 0;
        while (index < content.Length)
        {
            if (char.IsWhiteSpace(content[index]))
            {
                index++;
                continue;
            }

            var end = EndOfLexeme(content, index);
            yield return new(index, end);
            index = end;
        }
    }

    static IEnumerable<string> Tokens(string source)
    {
        foreach (var (line, inFence) in Lines(source))
        {
            if (inFence)
            {
                yield return line.Raw;
                continue;
            }

            foreach (var span in Spans(line.Content))
            {
                yield return span.Text(line.Content);
            }

            var raw = line.Raw[line.Indent..];
            var comment = SourceLineSplitter.CommentStart(raw);
            if (comment >= 0) yield return raw[comment..].TrimEnd();
        }
    }

    static int EndOfLexeme(string content, int index)
    {
        do
        {
            var current = content[index++];
            if (current is '"' or '`') index = EndOfLiteral(content, current, index);
        }
        while (index < content.Length && !char.IsWhiteSpace(content[index]));

        return index;
    }

    static int EndOfLiteral(string text, char delimiter, int index)
    {
        while (index < text.Length)
        {
            var current = text[index++];
            if (current == delimiter) break;
            if (current == '\\' && delimiter == '"' && index < text.Length) index++;
        }

        return index;
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct Span(int Start, int End)
    {
        internal string Text(string line) => line[Start..End];
    }
}
