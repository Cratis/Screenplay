// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces;

[SuppressMessage("Usage", "MA0182", Justification = "Used by the friend MCP assembly through InternalsVisibleTo.")]
internal static class ModelNotesEvidence
{
    internal static ImmutableArray<ModelNotesEvidenceCoverage> Coverage(ModelNotesDocument document, SemanticIdentityCatalog catalog, string? scope)
    {
        var notesByAnchor = EvidenceNotes(document).OrderBy(note => note.Id, StringComparer.Ordinal)
            .ToLookup(note => note.Anchor.SemanticId, StringComparer.Ordinal);
        return [.. catalog.Semantics
            .Where(assignment => CoveredKind(assignment.Address.Kind) && ModelNotesAnchors.InScope(assignment.Address, scope))
            .OrderBy(assignment => string.Join('\u001f', assignment.Address.Parts.Select(part => part.Key)), StringComparer.Ordinal)
            .ThenBy(assignment => assignment.Address.Kind)
            .Select(assignment => Entry(assignment, notesByAnchor[assignment.Id.ToString()]))];
    }

    internal static ImmutableHashSet<string> Cited(ModelNotesDocument document) => EvidenceNotes(document)
        .SelectMany(note => note.Refs).Select(reference => reference.Id).ToImmutableHashSet(StringComparer.Ordinal);

    static bool CoveredKind(SemanticKind kind) => kind is SemanticKind.Slice or SemanticKind.Command or SemanticKind.EventContract or SemanticKind.ReadModel or SemanticKind.Specification;

    static IEnumerable<ModelNote> EvidenceNotes(ModelNotesDocument document) => document.Notes.Where(note => note.Kind == "evidence");

    static ModelNotesEvidenceCoverage Entry(SemanticIdentityAssignment assignment, IEnumerable<ModelNote> notes) => new(
        assignment.Id.ToString(),
        ModelNotesAddress.From(assignment.Address),
        [.. notes.SelectMany(note => note.Refs).DistinctBy(reference => reference.Id, StringComparer.Ordinal)],
        [.. notes.Select(note => note.Id)]);
}

internal sealed record ModelNotesEvidenceCoverage(string SemanticId, ModelNotesAddress Address, ImmutableArray<ModelNotesReference> Evidence, ImmutableArray<string> NoteIds);
