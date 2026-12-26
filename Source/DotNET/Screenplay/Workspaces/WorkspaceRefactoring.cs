// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Dependencies;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceRefactoring(ScreenplayWorkspace workspace)
{
    // The complete candidate must bind every original absence obligation, at its unchanged position, to the migrated
    // original target, and only members bound to the renamed declaration may change their text.
    internal static void RequireAbsenceContinuity(
        WorkspaceAbsenceKeyBindings before,
        WorkspaceAbsenceKeyBindings after,
        Dictionary<SemanticAddress, SemanticAddress> migrations,
        SemanticAddress? renamed,
        string newName)
    {
        var remaining = after.Obligations.ToDictionary(obligation => obligation.Position);
        foreach (var previous in before.Obligations)
        {
            if (!remaining.Remove(previous.Position, out var current) ||
                !RetainsAbsenceTarget(previous, current, migrations) ||
                !RetainsAbsenceText(previous, current, renamed, newName))
            {
                throw new InvalidWorkspaceAuthoring($"Rename changes absence key binding at '{previous.Occurrence.Handle.Path}' ({previous.Text}). Capture, retargeting, and lost absence keys are not admitted.");
            }
        }

        if (remaining.Count > 0)
        {
            throw new InvalidWorkspaceAuthoring("Rename introduced unexpected absence key occurrences.");
        }
    }

    internal static bool Identifier(string? value) => !string.IsNullOrEmpty(value) && (char.IsLetter(value[0]) || value[0] == '_') && value.All(character => char.IsLetterOrDigit(character) || character == '_');

    internal WorkspaceAuthoringResult Rename(WorkspaceRenameRequest request)
    {
        if (request is null)
        {
            return Failure(WorkspaceConflictKind.InvalidOperation, "A rename request is required.");
        }

        if (request.ExpectedRevision != workspace.Revision)
        {
            return Failure(WorkspaceConflictKind.StaleWorkspaceRevision, "The rename has a stale workspace revision.");
        }

        if (request.ExpectedCatalogRevision != workspace.IdentityCatalog.Revision)
        {
            return Failure(WorkspaceConflictKind.StaleCatalogRevision, "The rename has a stale catalog revision.");
        }

        try
        {
            return RenameCore(request);
        }
        catch (Exception exception) when (exception is InvalidWorkspaceAuthoring or InvalidSemanticContract)
        {
            return Failure(WorkspaceConflictKind.InvalidOperation, exception.Message);
        }
    }

    static IEnumerable<WorkspaceSyntaxEntry> Ancestors(WorkspaceSyntaxEntry entry, WorkspaceSyntaxIndex index)
    {
        var current = entry.Parent is { } parent ? index.Find(parent) : null;
        while (current is not null)
        {
            yield return current;
            current = current.Parent is { } ancestor ? index.Find(ancestor) : null;
        }
    }

    static NavigationScreenTargets? NavigationScreens(WorkspaceSyntaxIndex index)
    {
        if (!index.Entries.Any(entry => entry.Node is NavigationTargetSyntax { Screen: not null })) return null;
        return new(PlayFolderMerge.Merge(
            index.Entries.Select(entry => entry.Node).OfType<ApplicationSyntax>()
                .Select(application => new CompilationResult<ApplicationSyntax>(application, [])).ToArray()).Value!);
    }

    static void RejectOpaque(ImmutableArray<WorkspaceDocument> documents, WorkspaceSyntaxIndex index, DeclarationRename rename, HashSet<WorkspaceNodeHandle> membershipUses)
    {
        var (target, request) = rename;
        foreach (var entry in index.Entries)
        {
            var typedPath = IsTypedRenamePath(index, target, entry, membershipUses);
            var named = WorkspaceOpaqueText.Named(entry.Node, request.ExpectedName, request.NewName) ??
                (typedPath ? null : PossibleReferenceName(entry.Node, request));
            if (named is not null)
            {
                throw new InvalidWorkspaceAuthoring($"Cannot prove reference safety through {entry.Kind} at '{Position(documents, entry)}' ({entry.Handle.Path}), which names '{named}'. Use explicit coordinated typed edits; canonical formatting does not make opaque references safe.");
            }

            RejectVariantOutputRename(target, entry, request);
            RejectNavigationTargetRename(documents, target, entry, request);
            RejectToolbarSliceRename(documents, target, entry, request);
            RejectPickerQueryRename(documents, target, entry, request);
            RejectProjectionEventTargetRename(documents, target, entry, request);

            if (target.Node is ReadModelSyntax && entry.Node is ProjectionSyntax { ReadModel: null } projection && projection.Name == request.ExpectedName)
            {
                throw new InvalidWorkspaceAuthoring("A projection's implicit output name is also its declaration identity. Make the output alias explicit before renaming this read model.");
            }
        }
    }

    static IEnumerable<string> NavigationNames(SyntaxNode node)
    {
        if (node is not NavigationTargetSyntax navigation)
        {
            return [];
        }

        return navigation.Feature is null ? [navigation.Module] : [navigation.Module, .. navigation.Feature.Split('.')];
    }

    static string? EventTarget(SyntaxNode node) => node switch
    {
        ProjectionSyntax projection => projection.ReadModel,
        ReducerSyntax reducer => reducer.ReadModel,
        _ => null
    };

    static string Position(ImmutableArray<WorkspaceDocument> documents, WorkspaceSyntaxEntry entry) =>
        $"{documents.Single(document => document.Id == entry.Handle.Document).Path.Value}({entry.Location.Line},{entry.Location.Column})";

    static IEnumerable<string> PossibleReferencePaths(SyntaxNode node) => node switch
    {
        PathExpressionSyntax path => [path.Path],
        ComparisonConditionSyntax condition => [condition.Left],
        ValidationRuleSyntax rule => [rule.Property],
        _ => PossibleScreenReferencePaths(node)
    };

    static IEnumerable<string> PossibleScreenReferencePaths(SyntaxNode node) => node switch
    {
        ScreenTableSyntax table => [table.Target],
        ScreenSummarySyntax summary => [summary.Target],
        FormFieldSyntax { From: { } source } => [source],
        _ => []
    };

    static void RejectRehearsalName(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, string newName)
    {
        if (target.Node is not RehearsalSyntax)
        {
            return;
        }

        if (RehearsalParser.ReservedNames.Contains(newName) || !RehearsalParser.IsValidName(newName))
        {
            throw new InvalidWorkspaceAuthoring($"'{newName}' cannot name a rehearsal: a rehearsal name starts with a letter followed by up to 31 letters, digits or hyphens, and 'Production' and 'Main' are reserved.");
        }

        if (index.Entries.Any(entry => entry.Handle != target.Handle && entry.Node is RehearsalSyntax rehearsal && string.Equals(rehearsal.Name, newName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidWorkspaceAuthoring($"The application already declares rehearsal '{newName}'; rehearsal names are unique ignoring case.");
        }
    }

    static void RejectHierarchyCollision(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, string newName)
    {
        if (target.Node is not (ModuleSyntax or FeatureSyntax))
        {
            return;
        }

        var scope = WorkspaceReferenceBindings.Scope(target, index);
        if (index.Entries.Any(entry => NamesDistinctHierarchy(entry, target, newName) &&
            WorkspaceReferenceBindings.Scope(entry, index).Segments.SequenceEqual(scope.Segments)))
        {
            throw new InvalidWorkspaceAuthoring($"Cannot merge distinct logical {target.Address!.Kind} declarations by renaming '{target.Address.Name}' to '{newName}'.");
        }
    }

    static EventSyntax[] ConsistentGenerations(IEnumerable<EventSyntax> declarations)
    {
        var generations = declarations.ToArray();
        if (generations.Select(declaration => declaration.Id ?? declaration.Name).Distinct(StringComparer.Ordinal).Skip(1).Any())
        {
            throw new InvalidWorkspaceAuthoring("Event generations have contradictory effective identity pins. Resolve them before renaming.");
        }

        return generations;
    }

    static WorkspaceEventRenameReport? EventRenameReport(WorkspaceEventMutability? mutability, bool pinAdded) => mutability is null ? null : new(mutability, pinAdded);

    static (WorkspaceEventMutability? Mutability, WorkspaceAuthoringResult? Refusal) EventRenameMutability(WorkspaceRenameRequest request, WorkspaceSyntaxEntry target, EventSyntax[] generations)
    {
        if (target.Node is not EventSyntax || request.NewName == request.ExpectedName)
        {
            return (null, null);
        }

        if (request.ReleaseBaseline?.Status == "unreadable")
        {
            return (null, Failure(WorkspaceConflictKind.UnreadableReleaseBaseline, "UnreadableReleaseBaseline: event rename mutability cannot be determined."));
        }

        // A logical rename affects every generation's stored name; any admitted revision requires a pin.
        var evidence = generations.Select(declaration => WorkspaceEventMutability.For(request.ReleaseBaseline, target.EventContractId, declaration.Generation)).ToArray();
        var mutability = evidence.FirstOrDefault(value => value.Basis == "baselined") ?? evidence[0];
        if (mutability.Basis == "baselined" && request.EventNeverPersisted)
        {
            return (mutability, Failure(WorkspaceConflictKind.BaselinedRevisionImmutable, "BaselinedRevisionImmutable: newGeneration is the only option for changing a stored event contract; rename must preserve its pin."));
        }

        return (mutability, null);
    }

    static string? PlannedEventId(EventSyntax declaration, WorkspaceRenameRequest request, bool unbaselined)
    {
        if (request.NewName == request.ExpectedName)
        {
            return declaration.Id;
        }

        var pin = declaration.Id ?? (request.EventNeverPersisted || unbaselined ? null : declaration.Name);
        if (request.EventNeverPersisted && pin == declaration.Name)
        {
            pin = null;
        }

        return pin == request.NewName ? null : pin;
    }

    static WorkspaceAuthoringResult Failure(WorkspaceConflictKind kind, string message) => new()
    {
        Conflicts = [new WorkspaceConflict { Kind = kind, Message = message }]
    };

    static void RejectSelectedScreenRename(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry? target)
    {
        if (target?.Node is not ScreenSyntax screen) return;
        var destinations = NavigationScreens(index);
        if (destinations is null) return;
        if (index.Entries.Select(entry => entry.Node).OfType<NavigationTargetSyntax>().Any(navigation => destinations.Resolve(navigation).Contains(screen)))
        {
            throw new InvalidWorkspaceAuthoring("A navigation item selects this screen. Rename it and the navigation 'screen' with explicit coordinated typed edits; renaming does not rewrite navigation screen targets.");
        }
    }

    static bool RetainsAbsenceTarget(WorkspaceAbsenceKeyObligation previous, WorkspaceAbsenceKeyObligation current, Dictionary<SemanticAddress, SemanticAddress> migrations) =>
        current.IsKey == previous.IsKey && previous.Target?.Address is { } original && current.Target?.Address is { } address &&
        (migrations.GetValueOrDefault(original) ?? original).Equals(address);

    static bool RetainsAbsenceText(WorkspaceAbsenceKeyObligation previous, WorkspaceAbsenceKeyObligation current, SemanticAddress? renamed, string newName) =>
        previous.IsKey || current.Text == (renamed?.Equals(previous.Target!.Address) == true ? newName : previous.Text);

    static void RejectVariantOutputRename(WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry, WorkspaceRenameRequest request)
    {
        if (target.Node is ReadModelSyntax && entry.Node is ProjectionVariantSyntax variant && variant.Name == request.ExpectedName)
        {
            throw new InvalidWorkspaceAuthoring("A projection variant names its output read model. Rename the variant and its read model with explicit coordinated typed edits; variant output continuity is not proven by this rename operation.");
        }
    }

    static void RejectNavigationTargetRename(ImmutableArray<WorkspaceDocument> documents, WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry, WorkspaceRenameRequest request)
    {
        if (entry.Node is NavigationTargetSyntax navigation && NamesNavigationTarget(navigation, target.Node, request.ExpectedName))
        {
            throw new InvalidWorkspaceAuthoring($"'{request.ExpectedName}' is the target of a navigation item at '{Position(documents, entry)}'. Rename it and the navigation 'target' with explicit coordinated typed edits; renaming does not rewrite navigation targets.");
        }
    }

    static bool NamesNavigationTarget(NavigationTargetSyntax navigation, SyntaxNode target, string expectedName) =>
        (target is ModuleSyntax && navigation.Module == expectedName) ||
        (target is FeatureSyntax && navigation.Feature?.Split('.').Contains(expectedName) == true);

    static void RejectToolbarSliceRename(ImmutableArray<WorkspaceDocument> documents, WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry, WorkspaceRenameRequest request)
    {
        if (entry.Node is ToolbarButtonSyntax { Slice: { } buttonSlice } && target.Node is SliceSyntax or FeatureSyntax or ModuleSyntax &&
            buttonSlice.Split('.').Contains(request.ExpectedName))
        {
            throw new InvalidWorkspaceAuthoring($"'{request.ExpectedName}' is named by the slice of a toolbar button at '{Position(documents, entry)}'. Rename it and the button's 'slice' with explicit coordinated typed edits; renaming does not rewrite toolbar button slices.");
        }
    }

    static void RejectPickerQueryRename(ImmutableArray<WorkspaceDocument> documents, WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry, WorkspaceRenameRequest request)
    {
        if (entry.Node is FormFieldChoicesSyntax choices && target.Node is QuerySyntax && choices.Query.Split('.')[^1] == request.ExpectedName)
        {
            throw new InvalidWorkspaceAuthoring($"Query '{request.ExpectedName}' is the query a picker reads ('choose from query {choices.Query}') at '{Position(documents, entry)}'. Rename it and the picker's query with explicit coordinated typed edits; renaming does not rewrite picker queries.");
        }
    }

    static void RejectProjectionEventTargetRename(ImmutableArray<WorkspaceDocument> documents, WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry, WorkspaceRenameRequest request)
    {
        if (target.Node is EventSyntax && EventTarget(entry.Node) is { } targeted && targeted.Split('.')[^1] == request.ExpectedName)
        {
            throw new InvalidWorkspaceAuthoring($"Event '{request.ExpectedName}' is the target of a projection or reducer ('=> {targeted}') at '{Position(documents, entry)}'. Rename the event and its '=>' target with explicit coordinated typed edits; event-target continuity is not proven by this rename operation.");
        }
    }

    static bool IsTypedRenamePath(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry, HashSet<WorkspaceNodeHandle> membershipUses) =>
        target.Node is EventStreamIdPartSyntax || IsMembershipUse(entry, membershipUses) ||
        (target.Node is QueryParameterSyntax { Matching: not null } && IsMatchingArgumentPath(index, entry));

    static bool IsMembershipUse(WorkspaceSyntaxEntry entry, HashSet<WorkspaceNodeHandle> membershipUses) =>
        membershipUses.Contains(entry.Handle) ||
        (entry.Parent is { } enclosing && membershipUses.Contains(enclosing) && entry.Node is PathExpressionSyntax);

    static bool IsMatchingArgumentPath(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry entry) =>
        entry.Node is PathExpressionSyntax or ComparisonConditionSyntax &&
        Ancestors(entry, index).Any(ancestor => ancestor.Node is QueryParameterSyntax { Matching: not null });

    static string? PossibleReferenceName(SyntaxNode node, WorkspaceRenameRequest request) => PossibleReferencePaths(node)
        .SelectMany(path => path.Split('.'))
        .FirstOrDefault(segment => segment == request.ExpectedName || segment == request.NewName);

    static bool NamesDistinctHierarchy(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry target, string newName) =>
        entry.Node.GetType() == target.Node.GetType() && entry.Address?.Equals(target.Address) == false &&
        WorkspaceReferenceBindings.Name(entry.Node) == newName;

    static TypeSyntax? CompositePropertyOwner(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry? target) =>
        target?.Node is PropertySyntax && target.Parent is { } parent ? index.Find(parent)?.Node as TypeSyntax : null;

    static bool HasRenameAddress(WorkspaceSyntaxEntry target) => target.Address is not null ||
        target.Node is SpecificationExampleSyntax or EventSourceSyntax or EventStreamSyntax or EventStreamIdPartSyntax or PersonaSyntax or AudienceSyntax or AvailabilitySyntax or
            RehearsalSyntax or SinkSyntax or SecretSyntax or SpecificationParameterSyntax or SpecificationCaseSyntax or SpecificationSyntax or ProvideSyntax;

    static bool SupportsRename(SyntaxNode node) =>
        node is ConceptSyntax or TypeSyntax or CommandSyntax or EventSyntax or ReadModelSyntax or QuerySyntax or QueryComputedFieldSyntax or QueryParameterSyntax { Matching: not null } or
            ModuleSyntax or FeatureSyntax or SliceSyntax or SpecificationExampleSyntax or SpecificationSyntax or ReactionSyntax or EventSourceSyntax or EventStreamSyntax or
            PersonaSyntax or AudienceSyntax or AvailabilitySyntax or RehearsalSyntax or SinkSyntax or SecretSyntax or SpecificationParameterSyntax or SpecificationCaseSyntax or EventStreamIdPartSyntax or ProvideSyntax;

    static void RejectConstraintRename(WorkspaceSyntaxEntry? target)
    {
        if (target?.Node is ConstraintSyntax)
        {
            throw new InvalidWorkspaceAuthoring("Constraint names are executable identity: renaming starts an empty constraint index and changes default rejection messages. Safe rename cannot preserve this contract; use explicit coordinated typed edits.");
        }
    }

    static void RequireRenameNames(WorkspaceSyntaxEntry target, WorkspaceRenameRequest request)
    {
        if (WorkspaceReferenceBindings.Name(target.Node) != request.ExpectedName || !(target.Node is RehearsalSyntax ? RehearsalParser.IsValidName(request.NewName) : Identifier(request.NewName)))
        {
            throw new InvalidWorkspaceAuthoring("The expected name must match exactly and the new name must be one unqualified identifier (letters, digits, underscore).");
        }
    }

    static EventSourceSyntax? RequireUniqueEventSource(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target)
    {
        var eventSource = target.Node as EventSourceSyntax ?? (target.Node is EventStreamSyntax && target.Parent is { } sourceParent ? index.Find(sourceParent)?.Node as EventSourceSyntax : null);
        if (eventSource is not null && index.Entries.Count(entry => entry.Node is EventSourceSyntax source && source.Name == eventSource.Name) > 1)
        {
            throw new InvalidWorkspaceAuthoring($"Event source '{eventSource.Name}' has more than one physical declaration. Rename requires one physical source and stream.");
        }

        return eventSource;
    }

    static void RejectSinkOrSecretCollision(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, WorkspaceRenameRequest request)
    {
        if (target.Node is SinkSyntax && index.Entries.Any(entry => IsDifferentSinkNamed(entry, target, request.NewName)))
        {
            throw new InvalidWorkspaceAuthoring($"The application already declares sink '{request.NewName}'; sink names are unique ignoring case.");
        }

        if (target.Node is SecretSyntax && index.Entries.Any(entry => IsDifferentSecretNamed(entry, target, request.NewName)))
        {
            throw new InvalidWorkspaceAuthoring($"The application already declares secret '{request.NewName}'; secret names are unique ignoring case.");
        }
    }

    static bool IsDifferentSinkNamed(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry target, string name) =>
        entry.Handle != target.Handle && entry.Node is SinkSyntax sink && string.Equals(sink.Name, name, StringComparison.OrdinalIgnoreCase);

    static bool IsDifferentSecretNamed(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry target, string name) =>
        entry.Handle != target.Handle && entry.Node is SecretSyntax secret && string.Equals(secret.Name, name, StringComparison.OrdinalIgnoreCase);

    static void RejectEventRouteCollision(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, WorkspaceRenameRequest request, EventSourceSyntax? eventSource)
    {
        if (target.Node is EventSourceSyntax && index.Entries.Any(entry => IsDifferentEventSourceNamed(entry, target, request.NewName)))
        {
            throw new InvalidWorkspaceAuthoring($"The application already declares event source '{request.NewName}'.");
        }

        if (target.Node is EventStreamSyntax && index.Entries.Any(entry => IsSiblingStreamNamed(entry, target, request.NewName)))
        {
            throw new InvalidWorkspaceAuthoring($"Event source '{eventSource!.Name}' already declares stream '{request.NewName}'.");
        }
    }

    static bool IsDifferentEventSourceNamed(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry target, string name) =>
        entry.Handle != target.Handle && entry.Node is EventSourceSyntax source && source.Name == name;

    static bool IsSiblingStreamNamed(WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry target, string name) =>
        entry.Handle != target.Handle && entry.Parent == target.Parent && entry.Node is EventStreamSyntax stream && stream.Name == name;

    static void RequireContainerDependencySafety(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, WorkspaceReferenceBindings bindings, WorkspaceRenameRequest request)
    {
        if (target.Node is not (ModuleSyntax or FeatureSyntax))
        {
            return;
        }

        var containers = index.Entries.Where(entry => entry.Node is ModuleSyntax or FeatureSyntax)
            .DistinctBy(entry => entry.Address).ToArray();
        var declarations = containers.Select(entry => new Declaration(WorkspaceReferenceBindings.Name(entry.Node)!, WorkspaceReferenceBindings.Scope(entry, index))).ToArray();
        foreach (var binding in bindings.Bindings.Where(binding => binding.Reference.Domain == WorkspaceReferenceDomain.Container && binding.Target is null))
        {
            var resolution = DeclaredDependencyTargets.Resolve(binding.Reference.Text, WorkspaceReferenceBindings.Scope(binding.Reference.Entry, index), declarations);
            var couldName = binding.Reference.Text.Split('.').Contains(request.ExpectedName, StringComparer.Ordinal) ||
                resolution.Ambiguous.Any(candidate => containers.Any(entry => IsRenamedDependencyCandidate(index, target, entry, candidate)));
            if (couldName)
            {
                throw new InvalidWorkspaceAuthoring($"Cannot prove a rename while dependency target '{binding.Reference.Text}' is {binding.Outcome}. Repair the declaration with a typed edit first.");
            }
        }
    }

    static bool IsRenameTarget(WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry) =>
        target.Address is { } address ? address.Equals(entry.Address) : target.Handle == entry.Handle;

    static bool IsRenamedDependencyCandidate(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, WorkspaceSyntaxEntry entry, Declaration candidate) =>
        WorkspaceReferenceBindings.Name(entry.Node) == candidate.Name &&
        WorkspaceReferenceBindings.Scope(entry, index).Segments.SequenceEqual(candidate.Scope.Segments) &&
        (IsRenameTarget(target, entry) || Ancestors(entry, index).Any(ancestor => IsRenameTarget(target, ancestor)));

    static RenameEdits CreateRenameEdits(WorkspaceSyntaxIndex index) => new(
        index.Entries.Where(entry => entry.Parent is null).ToDictionary(entry => entry.Handle.Document, entry => WorkspaceSyntaxMutation.Json(entry.Node)),
        []);

    static bool RewriteDeclarations(RenameEdits edits, WorkspaceSyntaxEntry[] declarations, WorkspaceRenameRequest request, Dictionary<EventSyntax, string?> plannedEventIds)
    {
        var insertsEventPin = false;
        foreach (var entry in declarations)
        {
            WorkspaceSyntaxMutation.Set(edits.Roots[entry.Handle.Document], $"{entry.Handle.Path}/name", request.NewName);
            if (entry.Node is EventSyntax declaration && request.NewName != request.ExpectedName)
            {
                var id = plannedEventIds[declaration];
                insertsEventPin |= declaration.Id is null && id is not null;
                WorkspaceSyntaxMutation.Set(edits.Roots[entry.Handle.Document], $"{entry.Handle.Path}/id", id);
            }

            edits.Touched.Add(entry.Handle.Document);
        }

        return insertsEventPin;
    }

    static void RewriteReferences(RenameEdits edits, WorkspaceSyntaxIndex index, WorkspaceReferenceBindings bindings, DeclarationRename rename)
    {
        foreach (var binding in bindings.Bindings.Where(binding => binding.Target?.Entry is not null))
        {
            // System/ability declarations are application-scoped and explicitly refused as rename targets.
            if (binding.Reference.Domain == WorkspaceReferenceDomain.Ability) continue;
            var replacement = ReferenceReplacement(index, binding, rename);
            if (replacement != binding.Reference.Text)
            {
                WorkspaceSyntaxMutation.Set(edits.Roots[binding.Reference.Entry.Handle.Document], binding.Reference.Path, replacement);
                edits.Touched.Add(binding.Reference.Entry.Handle.Document);
            }
        }
    }

    static string ReferenceReplacement(WorkspaceSyntaxIndex index, WorkspaceReferenceBinding binding, DeclarationRename rename)
    {
        var declaration = binding.Target!;
        var entry = declaration.Entry!;
        if (binding.Reference.Domain == WorkspaceReferenceDomain.Rehearsal)
        {
            return IsRenameTarget(rename.Target, entry) ? rename.Request.NewName : binding.Reference.Text;
        }

        var scope = WorkspaceReferenceBindings.Scope(entry, index).Segments.ToArray();
        var ancestors = RenameQualifiers(entry, index).ToArray();
        for (var position = 0; position < ancestors.Length; position++)
        {
            if (IsRenameTarget(rename.Target, ancestors[position]))
            {
                scope[position] = rename.Request.NewName;
            }
        }

        var name = IsRenameTarget(rename.Target, entry) ? rename.Request.NewName : declaration.Name;
        var segments = binding.Reference.Text.Split('.');
        return segments.Length == 1 ? name : string.Join('.', scope.TakeLast(segments.Length - 1).Append(name));
    }

    static void RewriteMembershipUses(RenameEdits edits, WorkspaceSyntaxEntry[] membershipUses, string newName)
    {
        foreach (var use in membershipUses)
        {
            var path = ((ComparisonConditionSyntax)use.Node).Left;
            WorkspaceSyntaxMutation.Set(edits.Roots[use.Handle.Document], $"{use.Handle.Path}/left", path[..(path.IndexOf('.') + 1)] + newName);
            edits.Touched.Add(use.Handle.Document);
        }
    }

    static void RewriteAbsenceMembers(RenameEdits edits, WorkspaceAbsenceKeyBindings absence, WorkspaceSyntaxEntry target, string newName)
    {
        // Only absence-key members bound to the renamed composite-type property are rewritten.
        foreach (var obligation in absence.Obligations.Where(obligation => !obligation.IsKey && target.Address?.Equals(obligation.Target!.Address) == true))
        {
            WorkspaceSyntaxMutation.Set(edits.Roots[obligation.Occurrence.Handle.Document], $"{obligation.Occurrence.Handle.Path}/name", newName);
            edits.Touched.Add(obligation.Occurrence.Handle.Document);
        }
    }

    static void CollectDocumentMigrations(WorkspaceSyntaxIndex index, DocumentId document, Dictionary<string, WorkspaceSyntaxEntry> after, RenameMigrations migrations)
    {
        foreach (var before in index.Entries.Where(entry => entry.Handle.Document == document && entry.Address is not null))
        {
            var current = after[before.Handle.Path].Address;
            if (current?.Equals(before.Address) == false)
            {
                migrations.References[before.Address!] = current;
                if (before.SemanticId is not null)
                {
                    migrations.Semantics[before.Address!] = current;
                }

                if (before.EventContractId is not null)
                {
                    migrations.Events[before.Address!] = current;
                }
            }
        }
    }

    static WorkspaceSyntaxEntry RequireRenameTarget(WorkspaceSyntaxEntry? target, TypeSyntax? propertyOwner, WorkspaceReferenceBindings? screenBindings)
    {
        if (target is not null && screenBindings is not null && IsDialogTarget(screenBindings, target))
        {
            RejectScreenNavigationReferences(screenBindings, target);
            return target;
        }

        if (target is null || !HasRenameAddress(target) || (propertyOwner is null && !SupportsRename(target.Node)))
        {
            throw new InvalidWorkspaceAuthoring("The target must be a current concept, type, composite-type property (not a read-model property or key part), command, event, read model, query, module, feature, slice, example, specification, reaction, event source, stream, stream id part, audience, availability, rehearsal, sink, secret or provide declaration handle.");
        }

        return target;
    }

    static bool IsDialogTarget(WorkspaceReferenceBindings bindings, WorkspaceSyntaxEntry screen) => bindings.Bindings.Any(binding =>
        binding.Target?.Entry?.Handle == screen.Handle && binding.Reference.Entry.Node is OpenScreenDialogActionSyntax or ToolbarItemSyntax { Kind: ToolbarItemKind.ScreenDialog });

    static void RejectScreenNavigationReferences(WorkspaceReferenceBindings bindings, WorkspaceSyntaxEntry screen)
    {
        if (bindings.Bindings.Any(binding => binding.Target?.Entry?.Handle == screen.Handle &&
            binding.Reference.Entry.Node is ScreenNavigateSyntax or NavigateActionSyntax or ToolbarItemSyntax { Kind: ToolbarItemKind.Navigate }))
        {
            throw new InvalidWorkspaceAuthoring("Navigation selects this screen. Rename it and its navigation references with explicit coordinated typed edits.");
        }
    }

    static IEnumerable<WorkspaceSyntaxEntry> Siblings(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target) =>
        index.Entries.Where(entry => entry.Handle != target.Handle && entry.Parent == target.Parent);

    static void RejectQueryParameterCollision(WorkspaceSyntaxIndex index, DeclarationRename rename)
    {
        var (target, request) = rename;
        if (target.Node is not QueryParameterSyntax) return;
        if (Siblings(index, target).Any(entry => entry.Node is QueryParameterSyntax argument && argument.Name == request.NewName))
        {
            throw new InvalidWorkspaceAuthoring($"The query already declares argument '{request.NewName}'.");
        }
    }

    static void RejectScopedRenameCollisions(WorkspaceSyntaxIndex index, DeclarationRename rename, TypeSyntax? propertyOwner)
    {
        var (target, request) = rename;
        if (propertyOwner?.Properties.Any(property => property.Name == request.NewName && property.Name != request.ExpectedName) == true)
        {
            throw new InvalidWorkspaceAuthoring($"Composite type '{propertyOwner.Name}' already declares property '{request.NewName}'.");
        }

        if (target.Node is ReactionSyntax && Siblings(index, target).Any(entry => entry.Node is ReactionSyntax && WorkspaceReferenceBindings.Name(entry.Node) == request.NewName))
        {
            throw new InvalidWorkspaceAuthoring($"The owning slice already declares {target.Kind} '{request.NewName}'.");
        }

        if (target.Node is SpecificationParameterSyntax or SpecificationCaseSyntax && HasNamedSibling(index, target, request.NewName))
        {
            throw new InvalidWorkspaceAuthoring($"The table already declares {target.Kind} '{request.NewName}'.");
        }
    }

    // Naming a concept or type 'Time' takes the name away from the primitive for the whole application.
    static void RejectPrimitiveTimeCapture(WorkspaceSyntaxIndex index, DeclarationRename rename)
    {
        var (target, request) = rename;
        if (target.Node is not (ConceptSyntax or TypeSyntax))
        {
            return;
        }

        // A concept's base is not a reference the rename rewrites, so freeing the name would hand it to the primitive.
        if (request.ExpectedName == PrimitiveNames.Time && request.NewName != PrimitiveNames.Time &&
            index.Entries.Any(entry => entry.Node is ConceptSyntax concept && string.Equals(concept.Type, PrimitiveNames.Time, StringComparison.Ordinal)))
        {
            throw new InvalidWorkspaceAuthoring("Rename would turn the concept base 'Time' into the primitive 'Time'. Change the base first.");
        }

        if (request.NewName != PrimitiveNames.Time ||
            PrimitiveNames.Claims(index.Entries.Select(entry => entry.Node)))
        {
            return;
        }

        if (index.Entries.Any(entry =>
                (entry.Node is TypeRefSyntax type && string.Equals(type.Name, PrimitiveNames.Time, StringComparison.Ordinal)) ||
                (entry.Node is ConceptSyntax concept && string.Equals(concept.Type, PrimitiveNames.Time, StringComparison.Ordinal))))
        {
            throw new InvalidWorkspaceAuthoring("Rename would capture existing uses of the primitive 'Time'. Choose another name.");
        }
    }

    static bool HasNamedSibling(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target, string newName) =>
        Siblings(index, target).Any(entry => entry.Node.GetType() == target.Node.GetType() && WorkspaceReferenceBindings.Name(entry.Node) == newName);

    static Dictionary<EventSyntax, string?> PlanEventIds(EventSyntax[] generations, WorkspaceRenameRequest request, WorkspaceEventMutability? mutability)
    {
        var plannedEventIds = generations.ToDictionary(declaration => declaration, declaration => PlannedEventId(declaration, request, mutability?.Basis == "notInBaseline"));
        if (plannedEventIds.Values.Select(id => id ?? request.NewName).Distinct(StringComparer.Ordinal).Skip(1).Any())
        {
            throw new InvalidWorkspaceAuthoring("Rename would give event generations contradictory effective identity pins. Resolve them before renaming.");
        }

        return plannedEventIds;
    }

    void RefuseAbilityRename(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry target)
    {
        var name = target.Node switch
        {
            SystemSyntax system => system.Name,
            AbilitySyntax ability when target.Parent is { } parent && index.Find(parent)?.Node is SystemSyntax owner => $"{owner.Name}.{ability.Name}",
            _ => WorkspaceReferenceBindings.Name(target.Node)
        };
        var invocation = WorkspaceReferenceMembers.All(index).FirstOrDefault(reference => reference.Domain == WorkspaceReferenceDomain.Ability &&
            (target.Node is SystemSyntax ? reference.Text.StartsWith($"{name}.", StringComparison.Ordinal) : reference.Text == name));
        var kind = target.Node is SystemSyntax ? "system" : "ability";
        var reason = invocation is null
            ? "its references are not rewritten by safe rename"
            : $"'invokes {invocation.Text}' at '{Position(workspace.Documents, invocation.Entry)}' would still name it";
        throw new InvalidWorkspaceAuthoring($"Cannot rename {kind} '{name}': {reason}. Rename the declaration and its references together with explicit edits.");
    }

    WorkspaceAuthoringResult RenameCore(WorkspaceRenameRequest request)
    {
        var index = WorkspaceSyntaxIndex.Create(workspace);
        var (plan, refusal) = PlanRename(index, request);
        return refusal ?? ProposeRename(request, plan!);
    }

    (RenamePlan? Plan, WorkspaceAuthoringResult? Refusal) PlanRename(WorkspaceSyntaxIndex index, WorkspaceRenameRequest request)
    {
        var selected = request.Target is null ? null : index.Find(request.Target);
        if (selected?.Node is QueryToneSyntax) return (new(WorkspaceQueryToneRename.Plan(workspace, index, selected, request), new([], [], [])), null);
        if (selected?.Node is QueryComputedFieldSyntax) return (new(WorkspaceComputedFieldRename.Plan(workspace, index, selected, request), new([], [], [])), null);
        if (selected?.Node is SystemSyntax or AbilitySyntax) RefuseAbilityRename(index, selected);
        RejectSelectedScreenRename(index, selected);
        var propertyOwner = CompositePropertyOwner(index, selected);
        RejectConstraintRename(selected);

        var screenBindings = selected?.Node is ScreenSyntax
            ? new WorkspaceReferenceBindings(index, includeStreamIdParts: true, includeScreenRenameReferences: true)
            : null;
        var target = RequireRenameTarget(selected, propertyOwner, screenBindings);
        RequireRenameNames(target, request);
        var rename = new DeclarationRename(target, request);
        RejectQueryParameterCollision(index, rename);
        return target.Node is ProvideSyntax
            ? (new(WorkspaceProvideRefactorings.Plan(workspace, index, target, request), new([], [], [])), null)
            : PlanDeclarationRename(index, rename, propertyOwner, screenBindings);
    }

    void RequireDeclarationRename(WorkspaceSyntaxIndex index, DeclarationRename rename, TypeSyntax? propertyOwner)
    {
        var (target, request) = rename;

        // A known hierarchy collision is already a conclusive refusal, even with incomplete source elsewhere.
        RejectHierarchyCollision(index, target, request.NewName);
        if (index.Entries.Count(entry => entry.Parent is null) != workspace.Documents.Length)
        {
            throw new InvalidWorkspaceAuthoring("Every document must parse before references can be proven safe.");
        }

        RejectScopedRenameCollisions(index, rename, propertyOwner);
        RejectPrimitiveTimeCapture(index, rename);
        var eventSource = RequireUniqueEventSource(index, target);
        RejectSinkOrSecretCollision(index, target, request);
        RejectRehearsalName(index, target, request.NewName);
        RejectEventRouteCollision(index, target, request, eventSource);
        RequireStreamPartTarget(index, target, request.NewName);
    }

    RenameBindings BindRename(WorkspaceSyntaxIndex index, DeclarationRename rename, TypeSyntax? propertyOwner, WorkspaceReferenceBindings? screenBindings)
    {
        var (target, request) = rename;
        var bindings = screenBindings ?? new WorkspaceReferenceBindings(index, includeStreamIdParts: true);
        var membershipUses = propertyOwner is not null
            ? WorkspaceQueryMembershipReferences.Uses(index, bindings, propertyOwner.Name, request.ExpectedName).ToArray()
            : [];
        if (target.Node is not (SpecificationParameterSyntax or SpecificationCaseSyntax))
        {
            RejectOpaque(workspace.Documents, index, rename, membershipUses.Select(use => use.Handle).ToHashSet());
        }

        bindings.RequireNoCollisions(entry => IsRenameTarget(target, entry), request.NewName);
        RequireStreamPartBindings(target, bindings);
        RequireContainerDependencySafety(index, target, bindings, request);

        var absence = new WorkspaceAbsenceKeyBindings(index, bindings);
        if (absence.Obligations.FirstOrDefault(obligation => obligation.Target is null) is { } debt)
        {
            throw new InvalidWorkspaceAuthoring($"Cannot prove a rename while absence key '{debt.Text}' at '{Position(workspace.Documents, debt.Occurrence)}' is unresolved ({debt.Reason}). Repair the absence key with a typed edit first.");
        }

        return new(bindings, membershipUses, absence);
    }

    void RequireStreamPartBindings(WorkspaceSyntaxEntry target, WorkspaceReferenceBindings bindings)
    {
        if (target.Node is not EventStreamIdPartSyntax) return;
        if (bindings.Bindings.FirstOrDefault(binding => binding.Reference.Domain == WorkspaceReferenceDomain.EventStreamIdPart && binding.Target is null) is { } unprovenPart)
        {
            throw new InvalidWorkspaceAuthoring($"Cannot prove a stream id part rename while mapping '{unprovenPart.Reference.Text}' at '{Position(workspace.Documents, unprovenPart.Reference.Entry)}' is {unprovenPart.Outcome}. Repair the route with a typed edit first.");
        }
    }

    (RenamePlan? Plan, WorkspaceAuthoringResult? Refusal) PlanDeclarationRename(WorkspaceSyntaxIndex index, DeclarationRename rename, TypeSyntax? propertyOwner, WorkspaceReferenceBindings? screenBindings)
    {
        RequireDeclarationRename(index, rename, propertyOwner);
        var bindings = BindRename(index, rename, propertyOwner, screenBindings);
        var (target, request) = rename;
        var declarations = index.Entries.Where(entry => IsRenameTarget(target, entry)).ToArray();
        var generations = ConsistentGenerations(declarations.Select(entry => entry.Node).OfType<EventSyntax>());
        var (mutability, refusal) = EventRenameMutability(request, target, generations);
        if (refusal is not null) return (null, refusal);

        var plannedEventIds = PlanEventIds(generations, request, mutability);
        var edits = CreateRenameEdits(index);
        var insertsEventPin = RewriteDeclarations(edits, declarations, request, plannedEventIds);
        RewriteReferences(edits, index, bindings.References, rename);
        RewriteMembershipUses(edits, bindings.MembershipUses, request.NewName);
        RewriteAbsenceMembers(edits, bindings.Absence, target, request.NewName);

        var (documents, migrations) = PlanRenameChanges(index, rename, edits);
        return (new(documents, migrations, Verify), null);

        WorkspaceAuthoringResult Verify(WorkspaceAuthoringResult result)
        {
            if (insertsEventPin) result = WorkspaceRepairVerification.RequireComments(result);
            if (!result.Accepted) return result;

            var candidateIndex = WorkspaceSyntaxIndex.Create(result.Workspace!);
            var candidateBindings = new WorkspaceReferenceBindings(candidateIndex, includeStreamIdParts: true, includeScreenRenameReferences: screenBindings is not null);
            var targetKeys = declarations.Select(WorkspaceReferenceBindings.Key).ToHashSet(StringComparer.Ordinal);
            candidateBindings.RequireNoCollisions(entry => targetKeys.Contains(WorkspaceReferenceBindings.Key(entry)));
            WorkspaceReferenceSafety.RequireRenameContinuity(bindings.References, candidateBindings);
            RequireAbsenceContinuity(bindings.Absence, new WorkspaceAbsenceKeyBindings(candidateIndex, candidateBindings), migrations.References, target.Address, request.NewName);

            return result with { EventRenameReport = EventRenameReport(mutability, insertsEventPin) };
        }
    }

    void CollectDialogScreenMigration(WorkspaceSyntaxIndex index, DeclarationRename rename, RenameMigrations migrations)
    {
        var (target, request) = rename;
        if (target.Node is not ScreenSyntax || request.ExpectedName == request.NewName)
        {
            return;
        }

        var application = workspace.IdentityCatalog.Application;
        var scope = WorkspaceReferenceBindings.Scope(target, index);
        var slice = target.Parent is { } parent && index.Find(parent) is { Node: SliceSyntax, Address: { } address } ? address : null;
        SemanticAddress Address(string name) => slice is not null
            ? SemanticAddress.ForScreen(slice, name)
            : SemanticAddress.ForFreeScreen(application, scope.Segments, name);

        var previous = Address(request.ExpectedName);
        if (workspace.IdentityCatalog.Semantics.Any(assignment => assignment.Address.Equals(previous)))
        {
            var current = Address(request.NewName);
            migrations.References.Add(previous, current);
            migrations.Semantics.Add(previous, current);
        }
    }

    (ImmutableArray<ReplaceWorkspaceSyntaxDocument> Documents, RenameMigrations Migrations) PlanRenameChanges(
        WorkspaceSyntaxIndex index, DeclarationRename rename, RenameEdits edits)
    {
        var migrations = new RenameMigrations([], [], []);
        CollectDialogScreenMigration(index, rename, migrations);
        var documents = ImmutableArray.CreateBuilder<ReplaceWorkspaceSyntaxDocument>();
        foreach (var document in edits.Touched)
        {
            var intended = WorkspaceSyntaxMutation.Syntax(edits.Roots[document]);
            var after = WorkspaceSyntaxIndex.ForSyntax(intended, workspace.IdentityCatalog).ToDictionary(entry => entry.Handle.Path, StringComparer.Ordinal);
            CollectDocumentMigrations(index, document, after, migrations);
            documents.Add(new ReplaceWorkspaceSyntaxDocument(document, intended));
        }

        return (documents.ToImmutable(), migrations);
    }

    WorkspaceAuthoringResult ProposeRename(WorkspaceRenameRequest request, RenamePlan plan)
    {
        var migrations = plan.Migrations;
        var touched = plan.Documents.Select(operation => operation.Document).ToHashSet();
        var result = new WorkspaceAuthoringTransaction(workspace, migrations.References, touched).Propose(new()
        {
            ExpectedRevision = request.ExpectedRevision,
            ExpectedCatalogRevision = request.ExpectedCatalogRevision,
            ReleaseBaseline = request.ReleaseBaseline,
            Formatting = request.Formatting,
            Validation = request.Validation,
            Documents = [.. plan.Documents.Select(document => document with { IsRename = true })],
            SemanticRenames = [.. migrations.Semantics.Select(pair => new SemanticIdentityRename(pair.Key, pair.Value))],
            EventRenames = [.. migrations.Events.Select(pair => new EventContractIdentityRename(pair.Key, pair.Value))]
        });
        return result.Accepted && plan.Verify is not null ? plan.Verify(result) : result;
    }

    readonly record struct DeclarationRename(WorkspaceSyntaxEntry Target, WorkspaceRenameRequest Request);

    sealed record RenamePlan(
        ImmutableArray<ReplaceWorkspaceSyntaxDocument> Documents,
        RenameMigrations Migrations,
        Func<WorkspaceAuthoringResult, WorkspaceAuthoringResult>? Verify = null);

    sealed record RenameBindings(WorkspaceReferenceBindings References, WorkspaceSyntaxEntry[] MembershipUses, WorkspaceAbsenceKeyBindings Absence);

    sealed record RenameEdits(Dictionary<DocumentId, JsonNode> Roots, HashSet<DocumentId> Touched);

    sealed record RenameMigrations(
        Dictionary<SemanticAddress, SemanticAddress> References,
        Dictionary<SemanticAddress, SemanticAddress> Semantics,
        Dictionary<SemanticAddress, SemanticAddress> Events);
}
