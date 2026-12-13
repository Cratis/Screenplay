// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceAuthoringReferences
{
    // Only a command replacement selecting an exact retained route can account for the type
    // candidate disappearing and the two route references appearing. Do not infer a route from
    // a property, waive debt checks, or excuse any other removed reference in the same proposal.
    static RouteReferenceChanges RouteCandidateSelections(
        WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, WorkspaceAuthoringRequest request)
    {
        var selections = new RouteReferenceChanges(new(StringComparer.Ordinal), new(StringComparer.Ordinal));
        WorkspacePhysicalReadView? previousFacts = null;
        WorkspacePhysicalReadView? currentFacts = null;
        foreach (var replacement in CommandReplacements(before, request))
        {
            if (replacement.Original.Stream is not null || replacement.Proposed.Stream is not { PropertyCandidate: null } route) continue;
            var selected = SelectRetainedRoute(before, replacement, route);
            if (selected is null) continue;
            var current = ProveCurrentRoute(before, after, replacement.Entry, new(selected, route));
            previousFacts ??= WorkspacePhysicalReadView.Create(before.Workspace);
            currentFacts ??= WorkspacePhysicalReadView.Create(after.Workspace);
            if (!previousFacts.IsComplete || !currentFacts.IsComplete || !SamePhysicalRoute(previousFacts, currentFacts, route))
            {
                throw ChangedPhysicalRoute(before, replacement.Entry, selected);
            }

            RecordRouteReferences(before, after, replacement.Entry, new(selected, current), selections);
        }

        return selections;
    }

    static CommandStreamSyntax? SelectRetainedRoute(WorkspaceSyntaxIndex before, CommandReplacement replacement, CommandStreamSyntax route)
    {
        var command = replacement.Original;
        var entry = replacement.Entry;
        var retained = command.StreamCandidates.Where(candidate => candidate.PropertyCandidate is not null).ToArray();
        if (retained.Length == 0) return null;
        var candidates = retained.Where(candidate => candidate.EventSource == route.EventSource && candidate.Stream == route.Stream &&
            RetainedRouteSpan(before.Workspace, entry, candidate)).Take(2).ToArray();
        if (candidates is not [var selected] || entry.Address is null)
        {
            throw UnprovenRouteSelection(before, entry, retained[0]);
        }

        var intended = command with
        {
            Stream = selected with { PropertyCandidate = null, StreamId = route.StreamId, StreamIdParts = route.StreamIdParts },
            StreamCandidates = [.. command.StreamCandidates.Where(candidate => !ReferenceEquals(candidate, selected))]
        };
        if (!SyntaxJson.StructurallyEqual(intended, replacement.Proposed)) throw UnprovenRouteSelection(before, entry, selected);

        return selected;
    }

    static CommandStreamSyntax ProveCurrentRoute(WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, WorkspaceSyntaxEntry entry, RouteSelection selection)
    {
        var owners = after.Entries.Where(value => value.Handle.Document == entry.Handle.Document && entry.Address!.Equals(value.Address) && value.Node is CommandSyntax).Take(2).ToArray();
        if (owners is not [var owner] || owner.Node is not CommandSyntax { Stream: { } current } ||
            !SyntaxJson.StructurallyEqual(current, selection.Replacement))
        {
            throw UnprovenRouteSelection(before, entry, selection.Candidate);
        }

        return current;
    }

    static void RecordRouteReferences(
        WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, WorkspaceSyntaxEntry entry, RouteSelection selection, RouteReferenceChanges selections)
    {
        var type = selection.Candidate.PropertyCandidate!.Type;
        var route = selection.Replacement;
        var candidateTypes = before.Entries.Where(value => ReferenceEquals(value.Node, type)).Take(2).ToArray();
        var routeEntries = after.Entries.Where(value => ReferenceEquals(value.Node, route)).Take(2).ToArray();
        if (candidateTypes is not [var candidateType] || routeEntries is not [var routeEntry]) throw UnprovenRouteSelection(before, entry, selection.Candidate);
        selections.Removed.Add(new WorkspaceReferenceMember(candidateType, "name", null, type.Name, WorkspaceReferenceDomain.Type).Key);
        selections.Introduced.Add(new WorkspaceReferenceMember(routeEntry, "eventSource", null, route.EventSource, WorkspaceReferenceDomain.EventSource).Key);
        selections.Introduced.Add(new WorkspaceReferenceMember(routeEntry, "stream", null, route.Stream, WorkspaceReferenceDomain.EventStream, route.EventSource).Key);
    }

    static InvalidWorkspaceAuthoring ChangedPhysicalRoute(WorkspaceSyntaxIndex before, WorkspaceSyntaxEntry entry, CommandStreamSyntax selected)
    {
        var type = selected.PropertyCandidate!.Type;
        var occurrence = before.Entries.FirstOrDefault(value => ReferenceEquals(value.Node, type)) ?? entry;
        return Refusal(
            "Cannot prove explicit stream candidate selection: the source and stream must have unchanged, unique physical declarations in resolved, complete source.",
            (new WorkspaceReferenceMember(occurrence, "name", null, type.Name, WorkspaceReferenceDomain.Type), before, "disappeared"));
    }

    static InvalidWorkspaceAuthoring UnprovenRouteSelection(WorkspaceSyntaxIndex before, WorkspaceSyntaxEntry command, CommandStreamSyntax candidate)
    {
        var type = candidate.PropertyCandidate!.Type;
        var occurrence = before.Entries.FirstOrDefault(entry => ReferenceEquals(entry.Node, type)) ?? command;

        return Refusal(
            "Cannot prove explicit stream candidate selection: select exactly one retained candidate without changing other command structure or its owner.",
            (new WorkspaceReferenceMember(occurrence, "name", null, type.Name, WorkspaceReferenceDomain.Type), before, "disappeared"));
    }

    static bool RetainedRouteSpan(ScreenplayWorkspace workspace, WorkspaceSyntaxEntry command, CommandStreamSyntax candidate)
    {
        var name = $"{candidate.EventSource}.{candidate.Stream}";
        var type = candidate.PropertyCandidate!.Type;
        if (!MatchesRetainedRouteSpan(candidate, name, type) || candidate.ReferenceLocation is not { } location) return false;
        var document = workspace.Documents.Single(document => document.Id == command.Handle.Document);
        var lines = SourceLineSplitter.Split(document.Text, path: document.Path.Value);
        var line = lines.SingleOrDefault(line => line.Number == location.Line);

        return line is not null && HasRouteText(line, location.Column - line.Indent - 1, name);
    }

    static bool MatchesRetainedRouteSpan(CommandStreamSyntax candidate, string name, TypeRefSyntax type) =>
        type.Name == name && candidate.ReferenceLocation == type.Location && candidate.ReferenceLength == name.Length;

    static bool HasRouteText(SourceLine line, int offset, string name) =>
        offset >= 0 && offset + name.Length <= line.Content.Length && line.Content.AsSpan(offset, name.Length).SequenceEqual(name);

    static bool SamePhysicalRoute(WorkspacePhysicalReadView before, WorkspacePhysicalReadView after, CommandStreamSyntax route)
    {
        var previous = PhysicalRouteOwners(before, route.EventSource);
        var current = PhysicalRouteOwners(after, route.EventSource);
        if (previous is not [var original] || current is not [var retained] || !SamePhysicalSource(original, retained))
        {
            return false;
        }
        var streams = before.Entries.Where(entry => entry.Parent == original.Handle && entry.Node is EventStreamSyntax stream && stream.Name == route.Stream).Take(2).ToArray();

        return streams.Length == 1;
    }

    static WorkspaceSyntaxEntry[] PhysicalRouteOwners(WorkspacePhysicalReadView facts, string source) =>
        [.. facts.Entries.Where(entry => entry.Node is EventSourceSyntax declaration && declaration.Name == source).Take(2)];

    static bool SamePhysicalSource(WorkspaceSyntaxEntry original, WorkspaceSyntaxEntry retained) =>
        original.Handle.Document == retained.Handle.Document && original.Handle.Path == retained.Handle.Path &&
        SyntaxJson.StructurallyEqual(original.Node, retained.Node);

    sealed record RouteSelection(CommandStreamSyntax Candidate, CommandStreamSyntax Replacement);
    sealed record RouteReferenceChanges(HashSet<string> Removed, HashSet<string> Introduced);
}
