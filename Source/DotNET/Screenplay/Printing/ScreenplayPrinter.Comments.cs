// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing;

public sealed partial class ScreenplayPrinter
{
    // The writer records the actual instance as it writes each declaration. Source text is never used
    // to identify an owner: equal-looking siblings may move independently after an AST edit.
    static string PrintComments(SyntaxNode root, ScreenplayWriter writer)
    {
        var comments = new List<(SyntaxNode Owner, SourceComment Comment)>();
        CollectComments(root, comments);
        if (comments.Count == 0)
        {
            return writer.ToString();
        }

        writer.ResolveEditedCollectionAnchors();
        var layout = new CommentLayout(writer.UnalignedLines());
        var parents = new Dictionary<SyntaxNode, SyntaxNode>(ReferenceEqualityComparer.Instance);
        CollectParents(root, parents);
        var anchors = new CommentAnchors(writer, parents);
        foreach (var (owner, comment) in comments.OrderBy(entry => entry.Comment.Line))
        {
            if (anchors.Find(owner, comment) is { } anchor)
            {
                layout.Add(owner, comment, anchor, owner != root);
            }
        }

        return layout.Render(writer);
    }

    static void CollectParents(SyntaxNode node, Dictionary<SyntaxNode, SyntaxNode> parents)
    {
        foreach (var child in ChildrenForComments(node))
        {
            parents[child] = node;
            CollectParents(child, parents);
        }
    }

    static void CollectComments(SyntaxNode node, List<(SyntaxNode Owner, SourceComment Comment)> comments)
    {
        comments.AddRange(node.SourceComments.Select(comment => (node, comment)));
        foreach (var child in ChildrenForComments(node))
        {
            CollectComments(child, comments);
        }
    }

    static IEnumerable<SyntaxNode> ChildrenForComments(SyntaxNode node)
    {
        var descriptor = SyntaxKinds.All.Single(kind => kind.Type == node.GetType());
        var hasOwnedMappings = node is AuthorizeSyntax gate && gate.References().Any(reference => reference.Mappings is not null);
        foreach (var member in descriptor.Members)
        {
            if (hasOwnedMappings && member.Name == "mappings") continue;

            foreach (var child in ChildNodes(member.Property.GetValue(node)))
            {
                yield return child;
            }
        }
    }

    static IEnumerable<SyntaxNode> ChildNodes(object? value) => value switch
    {
        SyntaxNode child => [child],
        IEnumerable children and not string => children.OfType<SyntaxNode>(),
        _ => []
    };
}
