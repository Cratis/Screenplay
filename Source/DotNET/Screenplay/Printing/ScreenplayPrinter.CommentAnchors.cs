// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Printing;

public sealed partial class ScreenplayPrinter
{
    /// <summary>
    /// The node a replaced single-valued directive gave way to, when a comment was written on the
    /// replaced line. Parsers record each replaced line as <c>omitted:&lt;directive&gt;:&lt;line&gt;</c>, and the
    /// directive's value lives in the owner's property of the same name (<c>file</c> in <c>File</c>,
    /// <c>by</c> in <c>By</c>, <c>handler</c> in <c>Handler</c>).
    /// </summary>
    /// <param name="owner"></param>
    /// <param name="line"></param>
    static SyntaxNode? RetainedDirectiveNode(SyntaxNode owner, int line)
    {
        foreach (var (key, location) in owner.DirectiveLocations)
        {
            if (location.Line != line || !key.StartsWith("omitted:", StringComparison.Ordinal))
            {
                continue;
            }

            var directive = key["omitted:".Length..key.LastIndexOf(':')];
            if (directive.Length == 0)
            {
                continue;
            }

            var property = char.ToUpperInvariant(directive[0]) + directive[1..];
            if (owner.GetType().GetProperty(property)?.GetValue(owner) is SyntaxNode retained)
            {
                return retained;
            }
        }

        return null;
    }

    private sealed record CommentAnchor(int Position, int First, bool Resolved, bool HasDirectiveLine);

    private sealed class CommentAnchors(ScreenplayWriter writer, Dictionary<SyntaxNode, SyntaxNode> parents)
    {
        internal CommentAnchor? Find(SyntaxNode owner, SourceComment comment)
        {
            if (!writer.Anchors.TryGetValue(PrintedOwner(owner), out var span))
            {
                return null;
            }

            writer.DirectiveAnchors.TryGetValue(owner, out var directiveLines);
            var hasDirectiveLine = directiveLines?.ContainsKey(comment.AnchorLine) == true;
            if (IsUnmatchedCollectionAnchor(owner, comment, hasDirectiveLine))
            {
                // An unmatched collection value has no printed line; in-place text edits
                // have already been matched to their authored slots. Never attach to a new neighbor.
                return null;
            }

            var resolved = DirectivePosition(owner, comment, directiveLines);
            var fallback = comment.Placement == SourceCommentPlacement.End ? span.Last : span.First;
            return new(resolved ?? fallback, span.First, resolved.HasValue, hasDirectiveLine);
        }

        static bool IsUnmatchedCollectionAnchor(SyntaxNode owner, SourceComment comment, bool hasDirectiveLine) =>
            !hasDirectiveLine && owner.DirectiveLocations.Any(entry =>
                DirectiveLocationKeys.IsCollectionKey(entry.Key) && entry.Value.Line == comment.AnchorLine);

        static int? PreviousAutomapPosition(SyntaxNode owner, SourceComment comment, Dictionary<int, int>? directiveLines)
        {
            if (!IsTrailingPreviousAutomap(owner, comment))
            {
                return null;
            }

            return owner.DirectiveLocations.TryGetValue("automap", out var location) ? PrintedLine(directiveLines, location.Line) : null;
        }

        static bool IsTrailingPreviousAutomap(SyntaxNode owner, SourceComment comment) =>
            comment.Placement == SourceCommentPlacement.Trailing && owner.DirectiveLocations.Any(entry =>
                entry.Value.Line == comment.AnchorLine && entry.Key.StartsWith("automap previous:", StringComparison.Ordinal));

        static int? PrintedLine(Dictionary<int, int>? directiveLines, int authoredLine) =>
            directiveLines?.TryGetValue(authoredLine, out var printedLine) == true ? printedLine : null;

        SyntaxNode PrintedOwner(SyntaxNode owner)
        {
            while (!writer.Anchors.ContainsKey(owner) && parents.TryGetValue(owner, out var parent))
            {
                owner = parent;
            }

            return owner;
        }

        int? DirectivePosition(SyntaxNode owner, SourceComment comment, Dictionary<int, int>? directiveLines) =>
            PrintedLine(directiveLines, comment.AnchorLine) ?? FitsSlotPosition(owner, comment.AnchorLine) ??
            RetainedPosition(owner, comment.AnchorLine) ?? PreviousAutomapPosition(owner, comment, directiveLines);

        int? FitsSlotPosition(SyntaxNode owner, int line)
        {
            if (owner is not ScreenTemplateSyntax { FitsSlotLocation: { } location } template || location.Line != line)
            {
                return null;
            }

            return writer.FitsSlotAnchors.TryGetValue(template, out var position) ? position : null;
        }

        int? RetainedPosition(SyntaxNode owner, int line) =>
            RetainedDirectiveNode(owner, line) is { } retained && writer.Anchors.TryGetValue(retained, out var span) ? span.First : null;
    }
}
