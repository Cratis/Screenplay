// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Printing;

public sealed partial class ScreenplayPrinter
{
    private sealed class CommentLayout(string[] lines)
    {
        readonly Dictionary<int, List<string>> _before = [];
        readonly Dictionary<int, List<string>> _after = [];
        readonly Dictionary<int, List<(string Text, bool Relocated)>> _trailing = [];

        internal void Add(SyntaxNode owner, SourceComment comment, CommentAnchor anchor, bool nestedOwner)
        {
            var position = Math.Clamp(anchor.Position, 0, lines.Length - 1);
            if (comment.Placement == SourceCommentPlacement.Trailing)
            {
                AddTrailing(owner, comment, anchor, position);
                return;
            }

            var atEnd = comment.Placement == SourceCommentPlacement.End;
            var indent = atEnd && nestedOwner ? Indent(lines[anchor.First]) + 2 : Indent(lines[position]);
            AddAt(comment.Placement == SourceCommentPlacement.Leading ? _before : _after, position, new string(' ', indent) + comment.Text);
        }

        internal string Render(ScreenplayWriter writer)
        {
            writer.AlignColumns(lines, StartsAfterComment);
            var result = new List<string>();
            for (var index = 0; index < lines.Length; index++)
            {
                if (writer.BlankBeforeColumn(index) && !StartsAfterComment(index)) result.Add(string.Empty);
                AddStacked(result, _before, index);
                AppendLine(result, index);
                AddStacked(result, _after, index);
            }

            return string.Join('\n', result) + '\n';
        }

        bool StartsAfterComment(int line) => _before.ContainsKey(line) || _after.ContainsKey(line - 1) ||
            (_trailing.TryGetValue(line - 1, out var side) && side.Count > 1 && side.Exists(comment => comment.Relocated));

        static int Indent(string line) => line.Length - line.TrimStart().Length;

        static bool NeedsOwnLine(SyntaxNode owner, int line, bool hasDirectiveLine) =>
            IsPolicyBodyLine(owner, line) || RetainedDirectiveNode(owner, line) is not null ||
            (hasDirectiveLine && IsOmittedDirective(owner, line));

        static bool IsPolicyBodyLine(SyntaxNode owner, int line) =>
            owner is AuthorizeSyntax or PolicyConditionSyntax && line != owner.Location.Line;

        static bool IsOmittedDirective(SyntaxNode owner, int line) => owner.DirectiveLocations.Any(entry =>
            entry.Key.StartsWith("omitted:", StringComparison.Ordinal) && entry.Value.Line == line);

        static bool IsRelocated(SyntaxNode owner, int line, CommentAnchor anchor) =>
            line != owner.Location.Line && (!anchor.Resolved || IsUnprintedDirective(owner, line, anchor.HasDirectiveLine));

        static bool IsUnprintedDirective(SyntaxNode owner, int line, bool hasDirectiveLine) =>
            !hasDirectiveLine && owner.DirectiveLocations.Values.Any(location => location.Line == line);

        static void AddAt<T>(Dictionary<int, List<T>> comments, int index, T value)
        {
            if (!comments.TryGetValue(index, out var entries))
            {
                comments[index] = entries = [];
            }

            entries.Add(value);
        }

        static void AddStacked(List<string> result, Dictionary<int, List<string>> comments, int index)
        {
            if (comments.TryGetValue(index, out var entries))
            {
                result.AddRange(entries);
            }
        }

        void AddTrailing(SyntaxNode owner, SourceComment comment, CommentAnchor anchor, int position)
        {
            var line = lines[position];
            var indent = Indent(line);

            // A trailing comment would change the language of the opening fence and make
            // the entire block unparseable. Keep it above the fence instead.
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal) || NeedsOwnLine(owner, comment.AnchorLine, anchor.HasDirectiveLine))
            {
                AddAt(_before, position, new string(' ', indent) + comment.Text);
                return;
            }

            // An unresolved body comment must never join the header's own comment.
            var relocated = IsRelocated(owner, comment.AnchorLine, anchor);
            var next = position + 1;
            if (relocated && IsBodyLine(next, indent))
            {
                // A comment on an omitted directive belongs to this owner's body.
                AddAt(_before, next, lines[next][..Indent(lines[next])] + comment.Text);
                return;
            }

            AddAt(_trailing, position, (comment.Text, relocated));
        }

        bool IsBodyLine(int index, int indent) => index < lines.Length && Indent(lines[index]) > indent;

        void AppendLine(List<string> result, int index)
        {
            var line = lines[index];
            if (!_trailing.TryGetValue(index, out var side))
            {
                result.Add(line);
                return;
            }

            var inline = Math.Max(0, side.FindIndex(entry => !entry.Relocated));

            // Ordinary trailing comments sharing a printed line retain the original inline behavior.
            var inlineComments = side.Where((entry, commentIndex) => !entry.Relocated || commentIndex == inline).Select(entry => entry.Text);
            result.Add(line + " " + string.Join(' ', inlineComments));
            var indent = line[..Indent(line)];
            foreach (var (entry, commentIndex) in side.Select((entry, commentIndex) => (entry, commentIndex)))
            {
                if (entry.Relocated && commentIndex != inline)
                {
                    result.Add(indent + entry.Text);
                }
            }
        }
    }
}
