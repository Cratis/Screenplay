// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceAuthoringReferences
{
    // A command replacement may explicitly select one retained property candidate. Prove the
    // exact structural relocation, without weakening correspondence for arbitrary removals/additions
    // or changing source/stream identities. All existing binding/debt checks still run afterward.
    static Dictionary<WorkspaceNodeHandle, ReferenceOccurrence> PropertyCandidatePromotions(
        WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, WorkspaceAuthoringRequest request)
    {
        var result = new Dictionary<WorkspaceNodeHandle, ReferenceOccurrence>();
        var comparer = (IEqualityComparer<SyntaxNode>)ReferenceEqualityComparer.Instance;
        var originalNodes = before.Entries.ToLookup(entry => entry.Node, comparer);
        var currentNodes = after.Entries.ToLookup(entry => entry.Node, comparer);
        var commandOwners = after.Entries.Where(entry => entry.Node is CommandSyntax && entry.Address is not null)
            .ToLookup(entry => (entry.Handle.Document, entry.Address));
        foreach (var replacement in CommandReplacements(before, request))
        {
            if (replacement.Entry.Address is null) continue;
            foreach (var candidate in replacement.Original.StreamCandidates.Where(candidate => candidate.PropertyCandidate is not null))
            {
                var selected = FindPromotedProperty(replacement, candidate, commandOwners);
                if (selected is null) continue;
                var originalTypes = originalNodes[candidate.PropertyCandidate!.Type].Take(2).ToArray();
                var selectedTypes = currentNodes[selected.Type].Take(2).ToArray();
                if (originalTypes is not [var original] || selectedTypes is not [var target]) continue;
                var reference = new WorkspaceReferenceMember(target, "name", null, selected.Type.Name, WorkspaceReferenceDomain.Type);
                result[original.Handle] = Occurrence(reference, after, []);
            }
        }

        return result;
    }

    static PropertySyntax? FindPromotedProperty(
        CommandReplacement replacement,
        CommandStreamSyntax candidate,
        ILookup<(DocumentId Document, SemanticAddress? Address), WorkspaceSyntaxEntry> commandOwners)
    {
        var command = replacement.Original;
        var property = candidate.PropertyCandidate!;
        var intended = command with
        {
            Properties = [.. command.Properties, property],
            StreamCandidates = [.. command.StreamCandidates.Where(value => !ReferenceEquals(value, candidate))]
        };
        if (!SyntaxJson.StructurallyEqual(intended, replacement.Proposed)) return null;
        var owners = commandOwners[(replacement.Entry.Handle.Document, replacement.Entry.Address)].Take(2).ToArray();
        if (owners is not [var owner] || owner.Node is not CommandSyntax current) return null;
        var properties = current.Properties.Where(value => SyntaxJson.StructurallyEqual(value, property)).Take(2).ToArray();

        return properties is [var selected] ? selected : null;
    }

    static IEnumerable<CommandReplacement> CommandReplacements(WorkspaceSyntaxIndex before, WorkspaceAuthoringRequest request)
    {
        foreach (var operation in request.Operations.OfType<ReplaceWorkspaceNode>())
        {
            var entry = before.Find(operation.Target);
            if (entry?.Node is CommandSyntax command && operation.Node is CommandSyntax replacement)
            {
                yield return new(entry, command, replacement);
            }
        }
    }

    sealed record CommandReplacement(WorkspaceSyntaxEntry Entry, CommandSyntax Original, CommandSyntax Proposed);
}
