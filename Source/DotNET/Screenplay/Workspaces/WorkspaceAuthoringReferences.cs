// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceAuthoringReferences
{
    internal static void Validate(ScreenplayWorkspace before, ScreenplayWorkspace after, WorkspaceAuthoringRequest request, ImmutableArray<Diagnostic>.Builder diagnostics, IReadOnlyDictionary<SemanticAddress, SemanticAddress>? referenceRenames)
    {
        var previousIndex = WorkspaceSyntaxIndex.Shared(before);
        var currentIndex = WorkspaceSyntaxIndex.Shared(after);
        var current = new WorkspaceReferenceBindings(currentIndex);
        if (WorkspaceReferenceLayout.Equivalent(before, after))
        {
            foreach (var binding in current.Bindings.Where(binding => binding.Target is null))
            {
                ReportDebt(binding, diagnostics);
            }

            return;
        }

        var migrations = referenceRenames?.ToDictionary(pair => pair.Key, pair => pair.Value) ?? [];
        foreach (var rename in request.SemanticRenames)
        {
            migrations[rename.PreviousAddress] = rename.CurrentAddress;
        }
        var targetMigrations = WorkspaceEventGenerationReferences.Targets(previousIndex, currentIndex, request.EventRevisionAdvancements, migrations);
        var comparison = new ReferenceComparison(previousIndex, currentIndex, migrations, targetMigrations);
        var previousBindings = new WorkspaceReferenceBindings(previousIndex).Bindings;
        var routeSelections = RouteCandidateSelections(previousIndex, currentIndex, request);
        var promotions = PropertyCandidatePromotions(previousIndex, currentIndex, request);
        var previous = previousBindings.GroupBy(binding => promotions.GetValueOrDefault(binding.Reference.Entry.Handle) ?? Occurrence(binding.Reference, previousIndex, migrations))
            .ToDictionary(group => group.Key, group => group.ToArray());
        var matched = new HashSet<string>(StringComparer.Ordinal);
        var introduced = new List<WorkspaceReferenceBinding>();
        foreach (var binding in current.Bindings)
        {
            var key = Occurrence(binding.Reference, currentIndex, []);
            previous.TryGetValue(key, out var matches);
            if (matches is { Length: > 1 })
            {
                throw Refusal($"Reference correspondence is not unique at '{binding.Reference.Key}'.", (binding.Reference, currentIndex, "current"));
            }

            var original = matches?.SingleOrDefault();
            if (original is null)
            {
                if (!routeSelections.Introduced.Contains(binding.Reference.Key)) introduced.Add(binding);
            }
            else
            {
                matched.Add(original.Reference.Key);
            }

            ValidateBindingChange(original, binding, comparison, request.ReferencePolicy, diagnostics);
        }

        var disappeared = previousBindings.Where(binding => !matched.Contains(binding.Reference.Key) && !routeSelections.Removed.Contains(binding.Reference.Key)).ToList();
        PairRelocated(introduced, disappeared, comparison);
        var ambiguous = disappeared.Select(binding => binding.Reference.Text).Intersect(introduced.Select(binding => binding.Reference.Text), StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (ambiguous.Count > 0)
        {
            throw Refusal(
                "A reference with the same text was both removed and added, so its occurrence correspondence is ambiguous. Use propose-move or semantic migrations to preserve identity, or split the proposal into removals and additions.",
                [.. disappeared.Where(binding => ambiguous.Contains(binding.Reference.Text)).Select(binding => (binding.Reference, previousIndex, "disappeared")),
                 .. introduced.Where(binding => ambiguous.Contains(binding.Reference.Text)).Select(binding => (binding.Reference, currentIndex, "introduced"))]);
        }
        if (routeSelections.Removed.Count > 0 && disappeared.Count > 0)
        {
            throw Refusal(
                "Explicit stream candidate selection cannot account for other removed references. Split the proposal into route selection and reference removals.",
                [.. disappeared.Select(binding => (binding.Reference, previousIndex, "disappeared")),
                 .. previousBindings.Where(binding => routeSelections.Removed.Contains(binding.Reference.Key)).Select(binding => (binding.Reference, previousIndex, "disappeared"))]);
        }
    }

    static void ValidateBindingChange(
        WorkspaceReferenceBinding? original,
        WorkspaceReferenceBinding binding,
        ReferenceComparison comparison,
        WorkspaceAuthoringReferencePolicy policy,
        ImmutableArray<Diagnostic>.Builder diagnostics)
    {
        if (original?.Target is { } resolved)
        {
            if (binding.Target is null || (original.Reference.Text == binding.Reference.Text && !SameTarget(resolved, binding.Target, comparison.Targets)))
            {
                throw Refusal($"Existing reference '{binding.Reference.Key}' would lose its resolved target or silently rebind unchanged reference text. Edit the reference explicitly to a valid target, or supply a semantic migration for a genuine identity rename.", (binding.Reference, comparison.After, "current"));
            }

            return;
        }

        if (binding.Target is { } target)
        {
            if (original is not null && original.Reference.Text == binding.Reference.Text &&
                !IsCreatedDeclaration(target, comparison.Before, comparison.After, comparison.Owners))
            {
                throw Refusal($"Existing reference binding debt at '{binding.Reference.Key}' would become resolved; its intended target cannot be inferred safely.", (binding.Reference, comparison.After, "current"));
            }

            return;
        }

        if (!IsUnchangedDebt(original, binding) && policy == WorkspaceAuthoringReferencePolicy.Safe)
        {
            throw Refusal($"New {binding.Outcome} {binding.Reference.Domain} reference '{binding.Reference.Text}' at '{binding.Reference.Key}'. Use Draft to retain deliberate reference debt.", (binding.Reference, comparison.After, original is null ? "introduced" : "current"));
        }

        ReportDebt(binding, diagnostics);
    }

    static bool IsUnchangedDebt(WorkspaceReferenceBinding? original, WorkspaceReferenceBinding binding) =>
        original is not null && original.Reference.Text == binding.Reference.Text && original.Outcome == binding.Outcome &&
        SyntaxJson.StructurallyEqual(original.Reference.Entry.Node, binding.Reference.Entry.Node);

    // Removing or reordering a sibling shifts the collection index in every later reference path, so an
    // unchanged reference looks like one that disappeared plus one that was introduced. Pair them only when
    // they are the same reference: same owner, same member, same text and the same resolved target. Anything
    // left unpaired is an independent edit unless the same text disappeared and appeared elsewhere.
    static void PairRelocated(
        List<WorkspaceReferenceBinding> introduced,
        List<WorkspaceReferenceBinding> disappeared,
        ReferenceComparison comparison)
    {
        foreach (var binding in introduced.ToArray())
        {
            var owner = Owner(binding.Reference, comparison.After, []);
            var match = disappeared.Find(candidate => IsRelocatedReference(candidate, binding, owner, comparison));
            if (match is not null)
            {
                disappeared.Remove(match);
                introduced.Remove(binding);
            }
        }
    }

    static bool IsRelocatedReference(WorkspaceReferenceBinding candidate, WorkspaceReferenceBinding binding, object owner, ReferenceComparison comparison) =>
        candidate.Reference.Domain == binding.Reference.Domain &&
        candidate.Reference.Member == binding.Reference.Member &&
        string.Equals(candidate.Reference.Text, binding.Reference.Text, StringComparison.Ordinal) &&
        Equals(Owner(candidate.Reference, comparison.Before, comparison.Owners), owner) &&
        candidate.Target is not null && binding.Target is not null &&
        SameTarget(candidate.Target, binding.Target, comparison.Targets);

    static object Owner(WorkspaceReferenceMember reference, WorkspaceSyntaxIndex index, Dictionary<SemanticAddress, SemanticAddress> migrations)
    {
        var occurrence = Occurrence(reference, index, migrations);
        return (object?)occurrence.Owner ?? occurrence.Document;
    }

    static InvalidWorkspaceAuthoring Refusal(string message, params (WorkspaceReferenceMember Reference, WorkspaceSyntaxIndex Index, string Change)[] occurrences)
    {
        var first = occurrences[0];
        var document = first.Index.Workspace.Documents.Single(document => document.Id == first.Reference.Entry.Handle.Document);
        var details = occurrences.Take(10).Select(occurrence =>
        {
            var reference = occurrence.Reference;
            var path = occurrence.Index.Workspace.Documents.Single(document => document.Id == reference.Entry.Handle.Document).Path;
            return $"{occurrence.Change}: '{reference.Text}' ({reference.Member}, {reference.Domain}) in '{path}' at {reference.Entry.Location.Line}:{reference.Entry.Location.Column} ({reference.Path})";
        });
        var remaining = occurrences.Length > 10 ? $"; and {occurrences.Length - 10} more" : string.Empty;

        return new($"{message} Occurrences: {string.Join("; ", details)}{remaining}.", document.Id, document.Path);
    }

    static void ReportDebt(WorkspaceReferenceBinding binding, ImmutableArray<Diagnostic>.Builder diagnostics) => diagnostics.Add(Diagnostic.Warning(
        DiagnosticCodes.AmbiguousReference,
        $"Reference debt: {binding.Outcome} {binding.Reference.Domain} '{binding.Reference.Text}' at '{binding.Reference.Path}'.",
        binding.Reference.Entry.Location));

    static bool IsCreatedDeclaration(WorkspaceReferenceDeclaration target, WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, Dictionary<SemanticAddress, SemanticAddress> migrations)
    {
        if (target.Entry?.Address is not { } address || migrations.ContainsValue(address) || before.Entries.Any(entry => address.Equals(entry.Address)))
        {
            return false;
        }

        var retained = after.Entries.Where(entry => entry.Address is not null).Select(entry => entry.Address!).ToHashSet();
        return before.Entries.Where(entry => entry.Address is not null).All(entry => retained.Contains(migrations.GetValueOrDefault(entry.Address!) ?? entry.Address!));
    }

    static bool SameTarget(WorkspaceReferenceDeclaration before, WorkspaceReferenceDeclaration after, Dictionary<SemanticAddress, SemanticAddress> migrations)
    {
        if (before.Entry?.Address is { } address)
        {
            return (migrations.GetValueOrDefault(address) ?? address).Equals(after.Entry?.Address);
        }

        return before.Key == after.Key;
    }

    static ReferenceOccurrence Occurrence(WorkspaceReferenceMember reference, WorkspaceSyntaxIndex index, Dictionary<SemanticAddress, SemanticAddress> migrations)
    {
        // A storyline step resolves from the application root wherever it stands, so its position carries no meaning:
        // steps correspond by kind and text, which lets a storyline be reordered, renamed or removed without rebinding.
        if (reference.Entry.Node is StorylineStepSyntax step)
        {
            return StorylineOccurrence(reference.Entry, index, step);
        }

        var owner = reference.Entry;
        while (owner.Address is null && owner.Parent is { } parent)
        {
            owner = index.Find(parent)!;
        }

        // An application/module/feature can have several physical fragments. Their child indices are
        // not logical occurrence keys; keep the document and physical path for those broad scopes.
        if (owner.Address is null || owner.Address.Kind is SemanticKind.Application or SemanticKind.Module or SemanticKind.Feature)
        {
            return new(null, reference.Entry.Handle.Document, reference.Path);
        }

        return new(migrations.GetValueOrDefault(owner.Address) ?? owner.Address, default, reference.Path[owner.Handle.Path.Length..]);
    }

    static ReferenceOccurrence StorylineOccurrence(WorkspaceSyntaxEntry occurrence, WorkspaceSyntaxIndex index, StorylineStepSyntax step)
    {
        var ordinal = index.Entries.TakeWhile(entry => !ReferenceEquals(entry, occurrence))
            .Count(entry => entry.Node is StorylineStepSyntax other && other.ElementKind == step.ElementKind && other.Target == step.Target);
        return new(null, default, $"storyline-step/{step.ElementKind}/{step.Target}/{ordinal}");
    }

    sealed record ReferenceComparison(
        WorkspaceSyntaxIndex Before,
        WorkspaceSyntaxIndex After,
        Dictionary<SemanticAddress, SemanticAddress> Owners,
        Dictionary<SemanticAddress, SemanticAddress> Targets);
    sealed record ReferenceOccurrence(SemanticAddress? Owner, DocumentId Document, string Member);
}
