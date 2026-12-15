// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;

namespace Cratis.Screenplay.Printing;

/// <summary>
/// Aligns only the field declarations and assignments marked by the syntax writer.
/// </summary>
internal sealed class ScreenplayColumnLayout
{
    readonly List<Row> _rows = [];
    readonly HashSet<int> _blanks = [];

    internal enum Shape
    {
        Field,
        Assignment
    }

    internal bool BlankBefore(int line) => _blanks.Contains(line);

    internal void Mark(int line, int indent, int nameLength, Shape shape, bool blankBefore)
    {
        var row = new Row(line, indent, nameLength, shape);
        if (blankBefore && _rows.Count > 0 && _rows[^1].IsAdjacentTo(row))
        {
            _blanks.Add(line);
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
                _rows[index].PadName(lines, width);
            }
        }
    }

    (int End, int Width) MeasureRun(int start, Func<int, bool>? startsAfterComment)
    {
        var end = start + 1;
        var width = _rows[start].NameLength;
        while (end < _rows.Count && Continues(_rows[end - 1], _rows[end], startsAfterComment))
        {
            width = Math.Max(width, _rows[end].NameLength);
            end++;
        }

        return (end, width);
    }

    bool Continues(Row previous, Row next, Func<int, bool>? startsAfterComment) =>
        previous.IsAdjacentTo(next) && !BlankBefore(next.Line) && startsAfterComment?.Invoke(next.Line) != true;

    [StructLayout(LayoutKind.Auto)]
    readonly record struct Row(int Line, int Indent, int NameLength, Shape Kind)
    {
        internal bool IsAdjacentTo(Row next) => Line + 1 == next.Line && Indent == next.Indent && Kind == next.Kind;

        internal void PadName(string[] lines, int width)
        {
            if (NameLength < width)
            {
                lines[Line] = lines[Line].Insert(Indent + NameLength, new string(' ', width - NameLength));
            }
        }
    }
}
