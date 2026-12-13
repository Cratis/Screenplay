// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceProductionRepairs
{
    internal static bool KeepsOtherDestinations(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry subject, WorkspaceAuthoringResult proposal) =>
        KeepsDestinations(index, subject, proposal, false, false);

    internal static bool KeepsDestinations(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry subject, WorkspaceAuthoringResult proposal, bool allowVersionChange, bool includeSubject) =>
        KeepsDestinations(index, subject, proposal, (allowVersionChange, includeSubject));

    static bool KeepsDestinations(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry subject, WorkspaceAuthoringResult proposal, (bool AllowVersionChange, bool IncludeSubject) options)
    {
        if (index.Workspace.Compilation.Value is not { } original) return false;
        if (SubjectPosition(index, subject) is not { } position) return false;
        if (!proposal.Accepted || proposal.Workspace!.Compilation.Value is not { } candidate) return false;
        if (!options.AllowVersionChange && !SameVersions(original.Model, candidate.Model)) return false;

        var subjectCommand = original.Documents.IdentityCatalog.ResolveSemantic(position.Command);
        return SameCommands(original.Model.Application, candidate.Model.Application, options.IncludeSubject ? null : (subjectCommand, position.Index));
    }

    static (SemanticAddress Command, int Index)? SubjectPosition(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry subject)
    {
        if (subject.Parent is not { } parent || index.Find(parent)?.Address is not { } address) return null;
        return subject.Index is { } position ? (address, position) : null;
    }

    static bool SameCommands(SemanticApplication original, SemanticApplication candidate, (SemanticId Command, int Index)? except)
    {
        var before = Commands(original).ToArray();
        var after = Commands(candidate).ToDictionary(value => value.Id);
        return before.Length == after.Count && before.All(producer =>
            after.TryGetValue(producer.Id, out var changed) && SameDestinations(producer, changed, except));
    }

    static bool SameVersions(ExecutableSemanticModel original, ExecutableSemanticModel candidate) =>
        original.LanguageVersion == candidate.LanguageVersion && original.SemanticVersion == candidate.SemanticVersion;

    static bool SameDestinations(SemanticCommand before, SemanticCommand after, (SemanticId Command, int Index)? except)
    {
        if (before.Produces.Length != after.Produces.Length) return false;
        for (var position = 0; position < before.Produces.Length; position++)
        {
            if (except == (before.Id, position)) continue;
            if (!SameDestination(before, after, position)) return false;
        }

        return true;
    }

    // Compare effective routing, not just the nullable override: changing a command's
    // default can reroute untouched sibling productions even within the same version.
    static bool SameDestination(SemanticCommand before, SemanticCommand after, int position)
    {
        var previous = before.Produces[position];
        var current = after.Produces[position];
        return previous.EventContract == current.EventContract &&
            (previous.Destination ?? before.Destination?.Value) == (current.Destination ?? after.Destination?.Value) &&
            (previous.Destination is null ? before.Destination?.Type : null) == (current.Destination is null ? after.Destination?.Type : null);
    }

    static IEnumerable<SemanticCommand> Commands(SemanticApplication application) => application.Modules
        .SelectMany(module => Commands(module.Features));

    static IEnumerable<SemanticCommand> Commands(IEnumerable<SemanticFeature> features) => features
        .SelectMany(feature => feature.Slices.SelectMany(slice => slice.Commands).Concat(Commands(feature.Features)));
}
