// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Printing;
using Cratis.Screenplay.Syntax;
using Shape = Cratis.Screenplay.Printing.ScreenplayColumnLayout.Shape;

namespace Cratis.Screenplay.Tool;

/// <summary>
/// Lays out the author's rows in place. Unlike the canonical syntax printer, this does not render syntax.
/// </summary>
internal static class ScreenplaySourceLayout
{
    internal static string Format(string source, ApplicationSyntax syntax)
    {
        var authored = ScreenplaySourceLexemes.Lines(source).ToArray();
        var shapes = new ColumnShapes(authored);
        shapes.VisitApplication(syntax);
        var columns = new ScreenplayColumnLayout();
        var indentation = new Indentation();
        var lines = new string[authored.Length];
        for (var index = 0; index < lines.Length; index++)
        {
            var shape = shapes.Rows.TryGetValue(index, out var found) ? found : (Shape?)null;
            lines[index] = LayoutLine(authored[index], indentation, shape, columns);
        }

        columns.Align(lines);
        return JoinLines(lines, authored, source);
    }

    static string LayoutLine((SourceLine Line, bool InFence) authored, Indentation indentation, Shape? shape, ScreenplayColumnLayout columns)
    {
        var (line, inFence) = authored;
        if (inFence) return line.Raw;
        if (line.Indent == line.Raw.Length) return string.Empty;

        var indent = indentation.Spaces(line);
        var text = line.Raw[line.Indent..].TrimEnd();
        var spans = ScreenplaySourceLexemes.Spans(line.Content).ToArray();
        var column = Column(line.Content, spans, shape);
        if (column is { } mark)
        {
            var prefix = spans[mark.Index - 1].End;
            var gap = new ScreenplayColumnLayout.Gap(indent + prefix, spans[mark.Index].Start - prefix);
            columns.Mark(new(line.Number - 1, indent, mark.Kind, gap));
        }

        return new string(' ', indent) + text;
    }

    static (int Index, Shape Kind)? Column(string content, ScreenplaySourceLexemes.Span[] spans, Shape? shape)
    {
        if (spans.Length < 2) return null;
        return shape switch
        {
            Shape.Field => (1, Shape.Field),
            Shape.Concept => spans.Length >= 4 && spans[2].Text(content) == ":" ? (2, Shape.Concept) : null,
            Shape.ValidationMessage => spans.Length >= 3 && spans[^2].Text(content) == "message" ? (spans.Length - 2, Shape.ValidationMessage) : null,
            _ => IsAssignment(content, spans) ? (1, Shape.Assignment) : null
        };
    }

    static bool IsAssignment(string content, ScreenplaySourceLexemes.Span[] spans) =>
        spans.Length >= 3 && spans[1].Text(content) == "=" && IsName(spans[0].Text(content));

    static bool IsName(string word) => (char.IsLetter(word[0]) || word[0] is '@' or '_') &&
        word.All(character => char.IsLetterOrDigit(character) || character is '@' or '_' or '-' or '.');

    static string JoinLines(string[] lines, (SourceLine Line, bool InFence)[] authored, string source)
    {
        var result = new List<string>(lines.Length);
        var finalNewline = source.EndsWith('\n');

        // The split's final empty item represents the terminator, not an author blank line.
        var count = finalNewline ? lines.Length - 1 : lines.Length;
        var previousBlank = false;
        for (var index = 0; index < count; index++)
        {
            var blank = !authored[index].InFence && lines[index].Length == 0;
            if (!blank || !previousBlank) result.Add(lines[index]);
            previousBlank = blank;
        }

        if (!finalNewline && previousBlank) result.RemoveAt(result.Count - 1);
        var newline = source.IndexOf('\n');
        var separator = newline > 0 && source[newline - 1] == '\r' ? "\r\n" : "\n";
        var formatted = string.Join(separator, result);
        return finalNewline ? formatted + separator : formatted;
    }

    sealed class ColumnShapes((SourceLine Line, bool InFence)[] authored) : ScreenplaySyntaxWalker
    {
        internal Dictionary<int, Shape> Rows { get; } = [];

        /// <inheritdoc />
        public override void VisitNode(SyntaxNode node)
        {
            var index = node.Location.Line - 1;
            if (!StartsLine(index, node)) return;
            if (ShapeOf(node) is { } shape) Rows.TryAdd(index, shape);
        }

        static Shape? ShapeOf(SyntaxNode node) => node switch
        {
            ConceptSyntax => Shape.Concept,
            ValidationRuleSyntax { Message: not null } => Shape.ValidationMessage,
            PropertySyntax or IdentityDetailSyntax or EventStreamIdPartSyntax or ResponseFieldSyntax { Type: not null } => Shape.Field,
            _ => null
        };

        bool StartsLine(int index, SyntaxNode node) =>
            index >= 0 && index < authored.Length && authored[index].Line.Location.Column == node.Location.Column;
    }

    sealed class Indentation
    {
        const int SpacesPerLevel = 2;
        readonly List<int> _levels = [0];

        internal int Spaces(SourceLine line)
        {
            var parent = _levels.FindLastIndex(level => level <= line.Indent);
            var depth = _levels[parent] == line.Indent ? parent : parent + 1;
            if (!line.IsBlank)
            {
                _levels.RemoveRange(depth, _levels.Count - depth);
                _levels.Add(line.Indent);
            }

            return depth * SpacesPerLevel;
        }
    }
}
