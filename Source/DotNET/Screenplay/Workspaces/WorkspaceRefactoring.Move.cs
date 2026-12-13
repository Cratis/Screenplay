// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Indexing;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

internal sealed partial class WorkspaceRefactoring
{
    static readonly string[] _moveWrapperMembers = ["kind", "name", "isPlacement"];

    internal WorkspaceAuthoringResult Move(WorkspaceMoveRequest request)
    {
        if (request is null) return Failure(WorkspaceConflictKind.InvalidOperation, "A move request is required.");
        if (request.ExpectedRevision != workspace.Revision) return Failure(WorkspaceConflictKind.StaleWorkspaceRevision, "The move has a stale workspace revision.");
        if (request.ExpectedCatalogRevision != workspace.IdentityCatalog.Revision) return Failure(WorkspaceConflictKind.StaleCatalogRevision, "The move has a stale catalog revision.");
        try
        {
            return MoveCore(request);
        }
        catch (Exception exception) when (exception is InvalidWorkspaceAuthoring or InvalidSemanticContract)
        {
            return Failure(WorkspaceConflictKind.InvalidOperation, $"Move '{MoveAddress(request.Target)}' to '{MoveAddress(request.NewParent)}' refused: {exception.Message}");
        }
    }

    static string MoveAddress(SemanticAddress? address) => address is null ? "unassigned" : $"{address.Kind}:{string.Join('.', address.Parts.Skip(1).Select(part => part.Key))}";

    static bool Within(SemanticAddress address, SemanticAddress prefix) => address.Parts.Length >= prefix.Parts.Length && address.Parts.Take(prefix.Parts.Length).SequenceEqual(prefix.Parts);

    static SemanticAddress MovedAddress(SemanticAddress address, WorkspaceMoveRequest request) => Within(address, request.Target)
        ? SemanticAddress.FromCanonical(address.Kind, [.. request.NewParent.Parts, .. address.Parts.Skip(request.Target.Parts.Length - 1)])
        : address;

    static void Detach(JsonNode node)
    {
        if (node.Parent is not JsonArray array) throw new InvalidWorkspaceAuthoring("The moved fragment must occupy a typed collection.");
        array.Remove(node);
    }

    static Dictionary<JsonNode, (DocumentId Document, string Path)> NodeLocations(Dictionary<DocumentId, JsonNode> roots)
    {
        var locations = new Dictionary<JsonNode, (DocumentId Document, string Path)>(ReferenceEqualityComparer.Instance);
        void Visit(JsonNode node, DocumentId document, string path)
        {
            locations.Add(node, (document, path));
            switch (node)
            {
                case JsonObject value:
                    VisitObject(value, document, path);
                    break;
                case JsonArray children:
                    VisitArray(children, document, path);
                    break;
            }
        }

        void VisitObject(JsonObject value, DocumentId document, string path)
        {
            foreach (var pair in value.Where(pair => pair.Value is not null)) Visit(pair.Value!, document, path + "/" + pair.Key);
        }

        void VisitArray(JsonArray children, DocumentId document, string path)
        {
            for (var index = 0; index < children.Count; index++)
            {
                if (children[index] is { } child) Visit(child, document, path + "/" + index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        foreach (var (document, root) in roots) Visit(root, document, string.Empty);
        return locations;
    }

    static JsonNode Destination(JsonNode root, SemanticAddress address, IReadOnlyList<string> placementScope)
    {
        var current = root;
        var scope = new List<string>();
        foreach (var part in address.Parts.Skip(1))
        {
            scope.Add(part.Key);
            var placement = scope.Count <= placementScope.Count && scope.SequenceEqual(placementScope.Take(scope.Count));
            var member = part.Kind == SemanticAddressPartKind.Module ? "modules" : "features";
            var children = (JsonArray)current[member]!;
            var next = children.FirstOrDefault(child => child!["name"]!.GetValue<string>() == part.Key);
            if (next is null)
            {
                SyntaxNode syntax = part.Kind == SemanticAddressPartKind.Module
                    ? new ModuleSyntax(part.Key, [], [], SourceLocation.Start) { IsPlacement = placement }
                    : new FeatureSyntax(part.Key, [], [], SourceLocation.Start) { IsPlacement = placement };
                next = WorkspaceSyntaxMutation.Json(syntax);
                children.Add(next);
            }
            current = next;
        }
        return current;
    }

    static bool EmptyWrapper(JsonNode node) => node is JsonObject value && value.All(pair => _moveWrapperMembers.Contains(pair.Key, StringComparer.Ordinal) || pair.Value is null or JsonArray { Count: 0 });

    static Dictionary<string, JsonNode> ExecutableContents(ScreenplayWorkspace source, bool declarationMembership)
    {
        var root = JsonNode.Parse(SemanticModelCanonicalJson.Serialize(source.Compilation.Value!.Model))!;
        var contents = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
        void Container(JsonNode node, bool slice)
        {
            foreach (var member in new[] { "modules", "features", "slices" })
            {
                if (node[member] is not JsonArray children) continue;
                foreach (var child in children.ToArray()) Container(child!, member == "slices");
                ((JsonObject)node).Remove(member);
            }
            if (declarationMembership && slice) SliceDeclarations((JsonObject)node, contents);
            contents.Add(node["id"]!.GetValue<string>(), node.DeepClone());
        }
        Container(root["application"]!, slice: false);
        return contents;
    }

    static void RequireExecutableMoveContinuity(ScreenplayWorkspace before, ScreenplayWorkspace after, bool declarationMembership)
    {
        if (!before.Compilation.Success)
        {
            if (after.Compilation.Success) throw new InvalidWorkspaceAuthoring("The move changes executable admission; the original model has no executable model to compare.");
            return;
        }
        if (!after.Compilation.Success) throw new InvalidWorkspaceAuthoring("The move made the executable model unavailable: " + string.Join(" | ", after.Compilation.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.Message)));
        var original = ExecutableContents(before, declarationMembership);
        var candidate = ExecutableContents(after, declarationMembership);
        if (declarationMembership) RequireSliceOwnedMembers(original, candidate);
        var differences = original.Keys.Union(candidate.Keys).Where(id => !original.TryGetValue(id, out var old) || !candidate.TryGetValue(id, out var current) || !JsonNode.DeepEquals(old, current)).ToArray();
        if (differences.Length > 0) throw new InvalidWorkspaceAuthoring("Executable model differs beyond ownership addresses (including inherited authorize): " + string.Join(", ", differences));
    }

    static ApplicationSyntax Merged(WorkspaceSyntaxIndex index) => PlayFolderMerge.Merge([.. index.Entries.Where(entry => entry.Parent is null).Select(entry => new CompilationResult<ApplicationSyntax>((ApplicationSyntax)entry.Node, []))]).Value ?? throw new InvalidWorkspaceAuthoring("Logical fragments cannot be merged for continuity validation.");

    static MoveRehome Rehome(SemanticAddress previous, SemanticAddress current, bool declaration = false) =>
        new(string.Join('.', previous.Parts.Skip(1).Select(part => part.Key)), string.Join('.', current.Parts.Skip(1).Select(part => part.Key)), declaration ? previous : null);

    static string Rehomed(string path, IReadOnlyList<MoveRehome> rehomes, Func<SemanticAddress, bool> applies)
    {
        foreach (var (prefix, replacement, declaration) in rehomes)
        {
            if (declaration is not null && !applies(declaration)) continue;
            if (declaration is not null && path == prefix) return replacement + path[prefix.Length..];
            if (path.StartsWith(prefix + ".", StringComparison.Ordinal)) return replacement + path[prefix.Length..];
        }
        return path;
    }

    static Dictionary<string, string> InheritedBehavior(WorkspaceSyntaxIndex index, IReadOnlyList<MoveRehome>? rehomes = null)
    {
        var bindings = new WorkspaceReferenceBindings(index, includeInteractions: true);
        var targets = new Dictionary<SyntaxNode, List<string>>(ReferenceEqualityComparer.Instance);
        var attachments = new Dictionary<SyntaxNode, JsonNode>(ReferenceEqualityComparer.Instance);
        foreach (var binding in bindings.Bindings.Where(binding => binding.Reference.Entry.Node is InteractionActionSyntax or BehaviorArgumentSyntax))
        {
            var ownerEntry = WorkspaceReferenceMembers.Parents(binding.Reference.Entry, index).First(entry => entry.Node is BehaviorSyntax or UsesBehaviorSyntax);
            var owner = ownerEntry.Node;
            if (!targets.TryGetValue(owner, out var values)) targets[owner] = values = [];
            var path = RehomeBehaviorBinding(binding, ownerEntry, rehomes, attachments);
            values.Add($"{binding.Reference.Domain}:{binding.Outcome}:{path}");
        }
        var named = index.Entries.Select(entry => entry.Node).OfType<BehaviorSyntax>().Where(behavior => behavior.Name is not null)
            .GroupBy(behavior => behavior.Name!).ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        string Fingerprint(SyntaxNode node)
        {
            var resolved = targets.GetValueOrDefault(node) ?? [];
            if (node is UsesBehaviorSyntax uses)
            {
                if (!named.TryGetValue(uses.Behavior, out var declarations) || declarations.Length != 1)
                    throw new InvalidWorkspaceAuthoring($"Inherited interaction behavior '{uses.Behavior}' cannot be resolved uniquely for move continuity.");
                resolved = [.. resolved, .. targets.GetValueOrDefault(declarations[0]) ?? []];
            }
            var attachment = (attachments.GetValueOrDefault(node) ?? WorkspaceSyntaxMutation.Json(node)).ToJsonString(new() { MaxDepth = 256 });
            return attachment + "|targets:" + string.Join(',', resolved);
        }
        var merged = WorkspaceSyntaxIndex.ForSyntax(Merged(index), index.Workspace.IdentityCatalog);
        var byHandle = merged.ToDictionary(entry => entry.Handle);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in merged.Where(entry => entry.Node is ScreenSyntax or CommandSyntax or QuerySyntax))
        {
            var ancestors = MoveAncestors(entry, byHandle);
            string[] members = entry.Node is ScreenSyntax ? ["Behaviors", "UsedBehaviors"] : ["Authorize"];
            var values = ancestors.SelectMany(node => members.Select(member => node.GetType().GetProperty(member)?.GetValue(node)))
                .SelectMany(BehaviorNodes)
                .Select(Fingerprint);
            var scope = ancestors.Where(node => node is ModuleSyntax or FeatureSyntax or SliceSyntax).Select(WorkspaceReferenceBindings.Name);
            result[$"{entry.Kind}:{string.Join('.', scope.Append(WorkspaceReferenceBindings.Name(entry.Node)))}"] = string.Join('|', values);
        }
        return result;
    }

    static string RehomeBehaviorBinding(
        WorkspaceReferenceBinding binding,
        WorkspaceSyntaxEntry owner,
        IReadOnlyList<MoveRehome>? rehomes,
        Dictionary<SyntaxNode, JsonNode> attachments)
    {
        var reference = binding.Reference;
        var target = binding.Target;
        if (target is null) return reference.Text;

        var path = string.Join('.', target.Scope.Segments.Append(target.Name));
        if (rehomes is null || target.Entry is not { } declaration) return path;

        var rehomed = Rehomed(path, rehomes, address => address.Equals(declaration.Address));
        if (!ReferenceEquals(rehomed, path) && reference.Text.Contains('.'))
        {
            RewriteBehaviorAttachment(owner, reference, attachments, rehomed);
        }

        return rehomed;
    }

    static void RewriteBehaviorAttachment(WorkspaceSyntaxEntry owner, WorkspaceReferenceMember reference, Dictionary<SyntaxNode, JsonNode> attachments, string replacement)
    {
        if (!attachments.TryGetValue(owner.Node, out var attachment)) attachments[owner.Node] = attachment = WorkspaceSyntaxMutation.Json(owner.Node);
        var referenceNode = WorkspaceSyntaxMutation.At(attachment, reference.Entry.Handle.Path[owner.Handle.Path.Length..]);
        SetMoveReference(referenceNode, reference, replacement);
    }

    static List<SyntaxNode> MoveAncestors(WorkspaceSyntaxEntry entry, Dictionary<WorkspaceNodeHandle, WorkspaceSyntaxEntry> byHandle)
    {
        var ancestors = new List<SyntaxNode>();
        var parent = entry.Parent;
        while (parent is not null)
        {
            var ancestor = byHandle[parent];
            ancestors.Add(ancestor.Node);
            parent = ancestor.Parent;
        }

        ancestors.Reverse();
        return ancestors;
    }

    static IEnumerable<SyntaxNode> BehaviorNodes(object? value) => value switch
    {
        IEnumerable<SyntaxNode> nodes => nodes,
        SyntaxNode node => [node],
        _ => []
    };

    static void RequireInheritedBehavior(WorkspaceSyntaxIndex before, WorkspaceSyntaxIndex after, IReadOnlyList<MoveRehome> rehomes)
    {
        var previous = InheritedBehavior(before, rehomes);
        var current = InheritedBehavior(after);
        foreach (var (key, value) in previous)
        {
            var separator = key.IndexOf(':');
            var path = key[(separator + 1)..];
            var migrated = key[..(separator + 1)] + Rehomed(path, rehomes, _ => true);
            if (current.GetValueOrDefault(migrated) != value)
            {
                throw new InvalidWorkspaceAuthoring($"Inherited authorize or screen on/uses interaction bindings differ at '{path}' -> '{migrated}': previous [{value}], current [{current.GetValueOrDefault(migrated)}].");
            }
        }
    }

    static bool SelectsMovedSlice(NavigationTargetSyntax navigation, NavigationScreenTargets? screens, SemanticAddress target) =>
        screens is not null && target.Kind == SemanticKind.Slice && screens.SelectsSlice(navigation, string.Join('.', target.Parts.Skip(1).Select(part => part.Key)));

    static bool CanMoveContainer(SemanticAddress? target, SemanticAddress? destination) => (target?.Kind, destination?.Kind) is
        (SemanticKind.Slice, SemanticKind.Feature) or (SemanticKind.Feature, SemanticKind.Module or SemanticKind.Feature);

    static void RequireMoveHandle(WorkspaceSyntaxIndex index, WorkspaceNodeHandle? handle, SemanticAddress address)
    {
        if (handle is not null && index.Find(handle)?.Address?.Equals(address) != true)
        {
            throw new InvalidWorkspaceAuthoring($"Occurrence handle does not resolve to logical address '{MoveAddress(address)}'.");
        }
    }

    static void RepairMovedReferences(MovePlan plan)
    {
        var prefix = plan.Request.Target.Parts.Skip(1).Select(part => part.Key).ToArray();
        foreach (var binding in plan.Bindings.Bindings)
        {
            var replacement = ReplacementForMovedReference(binding, plan, prefix);
            if (replacement is null) continue;

            var reference = binding.Reference;
            SetMoveReference(plan.Nodes[reference.Entry.Handle], reference, replacement);
            plan.Repairs.Add(new(reference.Entry.Handle, reference.Member, reference.Text, replacement));
            plan.Touched.Add(reference.Entry.Handle.Document);
        }
    }

    static string? ReplacementForMovedReference(WorkspaceReferenceBinding binding, MovePlan plan, string[] prefix)
    {
        if (binding.Target?.Entry is not { } target) return null;
        var scope = WorkspaceReferenceBindings.Scope(target, plan.Index).Segments;
        var names = scope.Append(binding.Target.Name).ToArray();
        if (!names.Take(prefix.Length).SequenceEqual(prefix)) return null;
        if (!binding.Reference.Text.Contains('.') && binding.Reference.Domain != WorkspaceReferenceDomain.Container) return null;

        var replacement = string.Join('.', plan.Request.NewParent.Parts.Skip(1).Select(part => part.Key).Concat(names.Skip(prefix.Length - 1)));
        return replacement == binding.Reference.Text ? null : replacement;
    }

    static void SetMoveReference(JsonNode owner, WorkspaceReferenceMember reference, string replacement)
    {
        if (reference.Index is { } position) owner[reference.Member]![position] = replacement;
        else owner[reference.Member] = replacement;
    }

    static void RemoveRedundantWrappers(MovePlan plan, WorkspaceSyntaxEntry[] fragments)
    {
        // Remove redundant empty physical wrappers, never the last occurrence of an old logical parent.
        foreach (var ancestor in fragments.SelectMany(fragment => Ancestors(fragment, plan.Index)).Where(entry => entry.Node is ModuleSyntax or FeatureSyntax).DistinctBy(entry => entry.Handle))
        {
            var node = plan.Nodes[ancestor.Handle];
            if (node.Parent is not JsonArray || !EmptyWrapper(node)) continue;
            if (HasOtherWrapper(plan, ancestor)) Detach(node);
        }
    }

    static bool HasOtherWrapper(MovePlan plan, WorkspaceSyntaxEntry ancestor) =>
        plan.Index.Entries.Count(entry => ancestor.Address!.Equals(entry.Address) && plan.Nodes[entry.Handle].Parent is not null) > 1;

    static void RequireLogicalParents(MovePlan plan, WorkspaceSyntaxIndex candidateIndex)
    {
        foreach (var container in plan.Index.Entries.Where(entry => entry.Node is ModuleSyntax or FeatureSyntax).Select(entry => entry.Address!).Distinct())
        {
            var expected = plan.Migrations.GetValueOrDefault(container) ?? container;
            if (!candidateIndex.Entries.Any(entry => expected.Equals(entry.Address))) throw new InvalidWorkspaceAuthoring($"The move lost logical parent '{MoveAddress(container)}'.");
        }
    }

    static bool ImportAffectsFragments(MovePlan plan, WorkspaceSyntaxEntry[] fragments, string[] oldParent, WorkspaceDocument[] matched)
    {
        var affected = matched.Where(document => plan.Index.Placement(document).Scope.SequenceEqual(oldParent) &&
            fragments.Any(fragment => fragment.Handle.Document == document.Id)).ToArray();
        return affected.Length > 0;
    }

    static void RequireExclusiveLiteralImport(MovePlan plan, WorkspaceDocument importer, FileImportSyntax import, WorkspaceDocument[] matched)
    {
        if (PlayGlob.HasWildcard(import.Pattern)) throw new InvalidWorkspaceAuthoring($"Import '{import.Pattern}' at '{importer.Path}' is a glob placing moved fragments; literal-path imports are required. Matched addresses: {string.Join(", ", matched.Select(document => document.Path.Value))}.");
        if (matched.Length != 1 || ImportPlacesOtherDeclarations(plan, matched[0].Id))
        {
            throw new InvalidWorkspaceAuthoring($"Import '{import.Pattern}' also places declarations outside '{MoveAddress(plan.Request.Target)}'.");
        }
    }

    static bool ImportPlacesContainer(WorkspaceSyntaxEntry entry, MovePlan plan, string[] oldParent) =>
        !Ancestors(entry, plan.Index).Any(ancestor => plan.Request.Target.Equals(ancestor.Address)) &&
        WorkspaceReferenceBindings.Scope(entry, plan.Index).Segments.SequenceEqual(oldParent);

    static bool ImportPlacesOtherDeclarations(MovePlan plan, DocumentId document) => plan.Index.Entries.Any(candidate =>
        candidate.Handle.Document == document && IsAuthoredDeclaration(candidate) && !Within(candidate.Address!, plan.Request.Target));

    static bool IsAuthoredDeclaration(WorkspaceSyntaxEntry entry) => entry.Address is not null &&
        entry.Node is not (ApplicationSyntax or ModuleSyntax { IsPlacement: true } or FeatureSyntax { IsPlacement: true });

    static bool PreservesReference(
        WorkspaceReferenceBinding original,
        WorkspaceReferenceBinding? candidate,
        MovePlan plan,
        Func<WorkspaceSyntaxEntry, WorkspaceSyntaxEntry?> counterpart)
    {
        if (candidate is null || candidate.Outcome != original.Outcome) return false;
        if (original.Target is null && original.Reference.Text != candidate.Reference.Text) return false;

        var originalTarget = original.Target?.Entry;
        if (originalTarget?.Address is { } address)
        {
            var expected = plan.Migrations.GetValueOrDefault(address) ?? address;
            return expected.Equals(candidate.Target?.Entry?.Address);
        }

        return originalTarget is not null
            ? counterpart(originalTarget)?.Handle == candidate.Target?.Entry?.Handle
            : original.Target?.Key == candidate.Target?.Key;
    }

    WorkspaceAuthoringResult MoveCore(WorkspaceMoveRequest request)
    {
        var index = WorkspaceSyntaxIndex.Create(workspace);
        if (index.Entries.Count(entry => entry.Parent is null) != workspace.Documents.Length) throw new InvalidWorkspaceAuthoring("Every document must parse and have resolved placement before moving.");
        if (request.Target is not null && _movableDeclarations.Contains(request.Target.Kind)) return MoveDeclaration(request, index);
        var (fragments, destinations, currentAddress) = ResolveContainerMove(request, index);
        RequireNoUnrewrittenMoveReferences(request.Target!, index);

        var bindings = new WorkspaceReferenceBindings(index, includeInteractions: true);
        bindings.RequireNoCollisions();
        var roots = index.Entries.Where(entry => entry.Parent is null).ToDictionary(entry => entry.Handle.Document, entry => WorkspaceSyntaxMutation.Json(entry.Node));
        var nodes = index.Entries.ToDictionary(entry => entry.Handle, entry => WorkspaceSyntaxMutation.At(roots[entry.Handle.Document], entry.Handle.Path));
        var touched = new HashSet<DocumentId>();
        var repairs = ImmutableArray.CreateBuilder<WorkspaceMoveReferenceRepair>();
        var migrations = index.Entries.Where(entry => entry.Address is not null).Select(entry => entry.Address!)
            .Concat(workspace.IdentityCatalog.Semantics.Select(assignment => assignment.Address))
            .Concat(workspace.IdentityCatalog.EventContracts.Select(assignment => assignment.Address))
            .Where(address => Within(address, request.Target!)).Distinct()
            .ToDictionary(address => address, address => MovedAddress(address, request));
        var plan = new MovePlan(
            request,
            index,
            bindings,
            roots,
            nodes,
            touched,
            repairs,
            migrations,
            [.. fragments.Select(fragment => fragment.Handle)],
            [Rehome(request.Target!, currentAddress)],
            DeclarationMove: false);
        RepairMovedReferences(plan);
        RelocateFragments(plan, fragments, destinations);
        RemoveRedundantWrappers(plan, fragments);
        return CompleteMove(plan);
    }

    (WorkspaceSyntaxEntry[] Fragments, WorkspaceSyntaxEntry[] Destinations, SemanticAddress CurrentAddress) ResolveContainerMove(
        WorkspaceMoveRequest request,
        WorkspaceSyntaxIndex index)
    {
        if (!CanMoveContainer(request.Target, request.NewParent))
        {
            throw new InvalidWorkspaceAuthoring("A slice destination must be a feature; a feature destination must be a module or feature; a command, event, read model, projection, query, reaction or capture destination must be a slice.");
        }
        var fragments = index.Entries.Where(entry => request.Target.Equals(entry.Address)).ToArray();
        var destinations = index.Entries.Where(entry => request.NewParent.Equals(entry.Address)).ToArray();
        if (fragments.Length == 0 || destinations.Length == 0) throw new InvalidWorkspaceAuthoring("Both logical addresses must exist in the current workspace.");
        RequireMoveHandle(index, request.TargetHandle, request.Target);
        RequireMoveHandle(index, request.NewParentHandle, request.NewParent);
        if (Within(request.NewParent, request.Target)) throw new InvalidWorkspaceAuthoring("A subtree cannot move into itself or a descendant.");
        var currentAddress = MovedAddress(request.Target, request);
        if (currentAddress.Equals(request.Target)) throw new InvalidWorkspaceAuthoring("The requested parent is already the target's parent (no-op).");
        var collision = index.Entries.FirstOrDefault(entry => currentAddress.Equals(entry.Address));
        if (collision is not null) throw new InvalidWorkspaceAuthoring($"Destination collision with '{MoveAddress(collision.Address)}' at '{Position(workspace.Documents, collision)}'.");
        return (fragments, destinations, currentAddress);
    }

    void RequireNoUnrewrittenMoveReferences(SemanticAddress target, WorkspaceSyntaxIndex index)
    {
        var movedNames = target.Parts.Skip(1).Select(part => part.Key).ToArray();
        var navigationScreens = NavigationScreens(index);
        var navigationTarget = index.Entries.FirstOrDefault(entry => entry.Node is NavigationTargetSyntax navigation &&
            (NavigationNames(navigation).Take(movedNames.Length).SequenceEqual(movedNames) || SelectsMovedSlice(navigation, navigationScreens, target)));
        if (navigationTarget is not null)
        {
            throw new InvalidWorkspaceAuthoring($"'{MoveAddress(target)}' is the target of a navigation item at '{Position(workspace.Documents, navigationTarget)}'. Move it and the navigation 'target' with explicit coordinated typed edits; moving does not rewrite navigation targets.");
        }

        var movedName = target.Parts[^1].Key;
        var buttonSlice = index.Entries.FirstOrDefault(entry => entry.Node is ToolbarButtonSyntax { Slice: { } slice } && slice.Split('.').Contains(movedName));
        if (buttonSlice is not null)
        {
            throw new InvalidWorkspaceAuthoring($"'{MoveAddress(target)}' is named by the slice of a toolbar button at '{Position(workspace.Documents, buttonSlice)}'. Move it and the button's 'slice' with explicit coordinated typed edits; moving does not rewrite toolbar button slices.");
        }
    }

    void RelocateFragments(MovePlan plan, WorkspaceSyntaxEntry[] fragments, WorkspaceSyntaxEntry[] destinations)
    {
        var placements = ReparentImports(plan, fragments, destinations);
        foreach (var fragment in fragments)
        {
            var node = plan.Nodes[fragment.Handle];
            var document = workspace.Documents.Single(document => document.Id == fragment.Handle.Document);
            var placement = placements.GetValueOrDefault(document.Id) ?? plan.Index.Placement(document).Scope;
            if (!plan.Request.NewParent.Parts.Skip(1).Select(part => part.Key).Take(placement.Count).SequenceEqual(placement))
                throw new InvalidWorkspaceAuthoring($"Document '{document.Path}' remains placed at '{string.Join('.', placement)}', outside destination '{MoveAddress(plan.Request.NewParent)}'.");
            Detach(node);
            var parentFragment = destinations.FirstOrDefault(destination => destination.Handle.Document == fragment.Handle.Document);
            var destination = parentFragment is null ? Destination(plan.Roots[fragment.Handle.Document], plan.Request.NewParent, placement) : plan.Nodes[parentFragment.Handle];
            ((JsonArray)destination[plan.Request.Target.Kind == SemanticKind.Slice ? "slices" : "features"]!).Add(node);
            plan.Touched.Add(fragment.Handle.Document);
        }
    }

    WorkspaceAuthoringResult CompleteMove(MovePlan plan)
    {
        var operations = plan.Touched.Select(document => (WorkspaceOperation)new ReplaceWorkspaceSyntaxDocument(document, WorkspaceSyntaxMutation.Syntax(plan.Roots[document]))).ToImmutableArray();
        var semanticRenames = workspace.IdentityCatalog.Semantics.Where(assignment => plan.Migrations.ContainsKey(assignment.Address)).Select(assignment => new SemanticIdentityRename(assignment.Address, plan.Migrations[assignment.Address])).ToImmutableArray();
        var eventRenames = workspace.IdentityCatalog.EventContracts.Where(assignment => plan.Migrations.ContainsKey(assignment.Address)).Select(assignment => new EventContractIdentityRename(assignment.Address, plan.Migrations[assignment.Address])).ToImmutableArray();
        var locations = NodeLocations(plan.Roots);
        var lineage = new Dictionary<(DocumentId Document, string Path), (DocumentId Document, string Path)>();
        foreach (var entry in plan.Index.Entries.Where(entry => plan.Touched.Contains(entry.Handle.Document)))
        {
            if (locations.TryGetValue(plan.Nodes[entry.Handle], out var location)) lineage[(entry.Handle.Document, entry.Handle.Path)] = location;
        }
        var result = new WorkspaceAuthoringTransaction(workspace, plan.Migrations, movedOccurrences: lineage).Propose(new()
        {
            ExpectedRevision = plan.Request.ExpectedRevision,
            ExpectedCatalogRevision = plan.Request.ExpectedCatalogRevision,
            Formatting = plan.Request.Formatting,
            Validation = plan.Request.Validation,
            Documents = operations,
            SemanticRenames = semanticRenames,
            EventRenames = eventRenames
        });
        if (!result.Accepted) return result;
        var candidateIndex = WorkspaceSyntaxIndex.Create(result.Workspace!);
        var candidateBindings = new WorkspaceReferenceBindings(candidateIndex, includeInteractions: true);
        candidateBindings.RequireNoCollisions();
        RequireMoveReferences(candidateIndex, candidateBindings, locations, plan);
        RequireLogicalParents(plan, candidateIndex);
        RequireInheritedBehavior(plan.Index, candidateIndex, plan.Rehomes);
        RequireExecutableMoveContinuity(workspace, result.Workspace!, plan.DeclarationMove);
        if (plan.DeclarationMove) RequireDeclarationObligations(plan, result.Workspace!);
        RequireNoRetiredMoveIdentities(result.Workspace!);
        return result with
        {
            MoveReport = new(
                [.. semanticRenames.Select(rename => new WorkspaceMoveIdentityMigration("semantic", workspace.IdentityCatalog.Semantics.Single(assignment => assignment.Address.Equals(rename.PreviousAddress)).Id.ToString(), rename.PreviousAddress, rename.CurrentAddress)),
                 .. eventRenames.Select(rename => new WorkspaceMoveIdentityMigration("event", workspace.IdentityCatalog.EventContracts.Single(assignment => assignment.Address.Equals(rename.PreviousAddress)).Id.ToString(), rename.PreviousAddress, rename.CurrentAddress))],
                plan.Repairs.ToImmutable(),
                plan.Moved)
            {
                SpecificationsCarried = plan.Carried,
                AddressMigrations = plan.Migrations
            }
        };
    }

    void RequireDeclarationObligations(MovePlan plan, ScreenplayWorkspace candidate)
    {
        var refusal = WorkspaceDeclarationMove.Obligations(WorkspaceAuthoringAnalysis.For(workspace).Source, WorkspaceAuthoringAnalysis.For(candidate).Source, plan.Migrations);
        if (refusal is not null) throw new InvalidWorkspaceAuthoring(refusal);
    }

    void RequireNoRetiredMoveIdentities(ScreenplayWorkspace candidate)
    {
        if (workspace.IdentityCatalog.Semantics.Any(old => !candidate.IdentityCatalog.Semantics.Any(current => current.Id == old.Id)) ||
            workspace.IdentityCatalog.EventContracts.Any(old => !candidate.IdentityCatalog.EventContracts.Any(current => current.Id == old.Id)))
        {
            throw new InvalidWorkspaceAuthoring("A move cannot retire any assigned semantic or event-contract identity.");
        }
    }

    Dictionary<DocumentId, IReadOnlyList<string>> ReparentImports(MovePlan plan, WorkspaceSyntaxEntry[] fragments, WorkspaceSyntaxEntry[] destinations)
    {
        var placements = new Dictionary<DocumentId, IReadOnlyList<string>>();
        var oldParent = plan.Request.Target.Parts.Skip(1).SkipLast(1).Select(part => part.Key).ToArray();
        foreach (var entry in plan.Index.Entries.Where(entry => entry.Node is FileImportSyntax))
        {
            if (!ImportPlacesContainer(entry, plan, oldParent)) continue;
            var importer = workspace.Documents.Single(document => document.Id == entry.Handle.Document);
            var import = (FileImportSyntax)entry.Node;
            var pattern = PlayGlob.Resolve(importer.Path.Value, import.Pattern);
            var matched = workspace.Documents.Where(document => document.Id != importer.Id && PlayGlob.IsMatch(pattern, document.Path.Value)).ToArray();
            if (!ImportAffectsFragments(plan, fragments, oldParent, matched)) continue;

            RequireExclusiveLiteralImport(plan, importer, import, matched);
            var destination = ImportReceiver(plan.Request.NewParent, destinations, import);
            RelocateImport(plan, entry, destination, matched[0]);
            placements[matched[0].Id] = [.. plan.Request.NewParent.Parts.Skip(1).Select(part => part.Key)];
        }

        return placements;
    }

    WorkspaceSyntaxEntry ImportReceiver(SemanticAddress parent, WorkspaceSyntaxEntry[] destinations, FileImportSyntax import)
    {
        var authored = destinations.Where(destination => destination.Node is not (ModuleSyntax { IsPlacement: true } or FeatureSyntax { IsPlacement: true })).ToArray();
        var ownNamed = authored.Where(destination => Path.GetFileNameWithoutExtension(workspace.Documents.Single(document => document.Id == destination.Handle.Document).Path.Value) == parent.Name).ToArray();
        var receiver = authored.Length == 1 ? authored : ownNamed;
        return (receiver.Length == 1 ? receiver[0] : null)
            ?? throw new InvalidWorkspaceAuthoring($"Split destination '{MoveAddress(parent)}' has no single own-named file for import '{import.Pattern}'.");
    }

    void RelocateImport(MovePlan plan, WorkspaceSyntaxEntry entry, WorkspaceSyntaxEntry destination, WorkspaceDocument matched)
    {
        var destinationDocument = workspace.Documents.Single(document => document.Id == destination.Handle.Document);
        var node = plan.Nodes[entry.Handle];
        Detach(node);
        node["pattern"] = Path.GetRelativePath(Path.GetDirectoryName(destinationDocument.Path.Value) is { Length: > 0 } directory ? directory : ".", matched.Path.Value).Replace('\\', '/');
        ((JsonArray)plan.Nodes[destination.Handle]["fileImports"]!).Add(node);
        plan.Touched.Add(entry.Handle.Document);
        plan.Touched.Add(destination.Handle.Document);
    }

    void RequireMoveReferences(
        WorkspaceSyntaxIndex after,
        WorkspaceReferenceBindings current,
        Dictionary<JsonNode, (DocumentId Document, string Path)> locations,
        MovePlan plan)
    {
        var entries = after.Entries.ToDictionary(entry => (entry.Handle.Document, entry.Handle.Path));
        WorkspaceSyntaxEntry? Counterpart(WorkspaceSyntaxEntry original)
        {
            return locations.TryGetValue(plan.Nodes[original.Handle], out var location) ? entries.GetValueOrDefault(location) : null;
        }
        var currentByOccurrence = current.Bindings.ToDictionary(binding => (binding.Reference.Entry.Handle, binding.Reference.Member, binding.Reference.Index));
        var remaining = current.Bindings.Select(binding => binding.Reference.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var binding in plan.Bindings.Bindings)
        {
            var occurrence = Counterpart(binding.Reference.Entry);
            var candidate = occurrence is null ? null : currentByOccurrence.GetValueOrDefault((occurrence.Handle, binding.Reference.Member, binding.Reference.Index));
            if (candidate is not null) remaining.Remove(candidate.Reference.Key);
            if (!PreservesReference(binding, candidate, plan, Counterpart))
            {
                RequireQualifiedMoveReference(plan, binding);
                throw new InvalidWorkspaceAuthoring($"Reference capture, ambiguity or loss at '{binding.Reference.Key}': '{binding.Reference.Text}' ({binding.Outcome}, {MoveAddress(binding.Target?.Entry?.Address)}) -> '{candidate?.Reference.Text}' ({candidate?.Outcome}, {MoveAddress(candidate?.Target?.Entry?.Address)}). Candidates: {string.Join(", ", after.Entries.Where(entry => WorkspaceReferenceBindings.Name(entry.Node) == binding.Reference.Text.Split('.')[^1]).Select(entry => entry.Address is null ? entry.Handle.Path : MoveAddress(entry.Address)))}.");
            }
        }
        if (remaining.Count > 0) throw new InvalidWorkspaceAuthoring("Move introduced unexpected reference occurrences: " + string.Join(", ", remaining));
    }

    void RequireQualifiedMoveReference(MovePlan plan, WorkspaceReferenceBinding binding)
    {
        if (!plan.DeclarationMove || binding.Reference.Text.Contains('.')) return;
        if (binding.Target?.Entry?.Address is { } moved && plan.Migrations.ContainsKey(moved))
        {
            throw new InvalidWorkspaceAuthoring($"The move would change what '{binding.Reference.Text}' at '{Position(workspace.Documents, binding.Reference.Entry)}' refers to; qualify the reference to '{binding.Reference.Text}' as '{string.Join('.', moved.Parts.Skip(1).Select(part => part.Key))}' first.");
        }
    }
}
