// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Cratis.Screenplay.Printing;

/// <summary>
/// Aligns marked columns in both authored and canonically printed rows.
/// </summary>
internal sealed class ScreenplayColumnLayout
{
    readonly List<Row> _rows = [];
    readonly HashSet<int> _blanks = [];

    internal enum Shape
    {
        Field,
        Assignment,
        Concept,
        ValidationMessage
    }

    internal bool BlankBefore(int line) => _blanks.Contains(line);

    internal void Mark(Row row, bool blankBefore = false)
    {
        if (blankBefore && ContinuesPreviousRow(row))
        {
            _blanks.Add(row.Line);
        }

        _rows.Add(row);
    }

    internal void Align(string[] lines, Func<int, bool>? startsAfterComment = null)
    {
        var index = 0;
        while (index < _rows.Count)
        {
            var (end, width) = MeasureRun(index, startsAfterComment);
            for (; index < end; index++)
            {
                _rows[index].Align(lines, width);
            }
        }
    }

    (int End, int Width) MeasureRun(int start, Func<int, bool>? startsAfterComment)
    {
        var end = start + 1;
        var width = _rows[start].PrefixLength;
        while (end < _rows.Count && Continues(_rows[end - 1], _rows[end], startsAfterComment))
        {
            width = Math.Max(width, _rows[end].PrefixLength);
            end++;
        }

        return (end, width);
    }

    bool ContinuesPreviousRow(Row row) => _rows.Count > 0 && _rows[^1].IsAdjacentTo(row);

    bool Continues(Row previous, Row next, Func<int, bool>? startsAfterComment) =>
        previous.IsAdjacentTo(next) && !BlankBefore(next.Line) && startsAfterComment?.Invoke(next.Line) != true;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct Gap(int Start, int Length);

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct Row(int Line, int Indent, Shape Kind, Gap Gap)
    {
        internal int PrefixLength => Gap.Start - Indent;

        internal bool IsAdjacentTo(Row next) => Line + 1 == next.Line && Indent == next.Indent && Kind == next.Kind;

        internal void Align(string[] lines, int width)
        {
            var widthInSpaces = width - PrefixLength + 1;
            var text = lines[Line];
            if (Gap.Length != widthInSpaces || text.AsSpan(Gap.Start, widthInSpaces).ContainsAnyExcept(' '))
            {
                lines[Line] = string.Concat(text.AsSpan(0, Gap.Start), new string(' ', widthInSpaces), text.AsSpan(Gap.Start + Gap.Length));
            }
        }
    }
}
