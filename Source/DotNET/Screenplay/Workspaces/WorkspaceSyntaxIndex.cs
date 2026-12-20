// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Files;
using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Workspaces;

/// <summary>
/// Represents one source occurrence. Multiple module/feature occurrences can share one logical address.
/// Unsupported semantic kinds deliberately have no address or stable semantic identity.
/// </summary>
public sealed record WorkspaceSyntaxEntry
{
    /// <summary>
    /// Gets the revision-bound occurrence handle.
    /// </summary>
    public required WorkspaceNodeHandle Handle { get; init; }

    /// <summary>
    /// Gets the parent occurrence, or null for a document root.
    /// </summary>
    public WorkspaceNodeHandle? Parent { get; init; }

    /// <summary>
    /// Gets the camel-case parent member, or null for a document root.
    /// </summary>
    public string? Member { get; init; }

    /// <summary>
    /// Gets the original collection index, or null for a singular child or document root.
    /// </summary>
    public int? Index { get; init; }

    /// <summary>
    /// Gets the concrete CLR syntax kind.
    /// </summary>
    public string Kind => Node.GetType().Name;

    /// <summary>Gets the expected rename name when the syntax carries one.</summary>
    public string? RenameName => WorkspaceReferenceBindings.Name(Node) ?? Address?.Name;

    /// <summary>
    /// Gets the original typed syntax, suitable for structural expectations and replacements.
    /// </summary>
    public required SyntaxNode Node { get; init; }

    /// <summary>
    /// Gets the original source location.
    /// </summary>
    public SourceLocation Location => Node.Location;

    /// <summary>
    /// Gets the semantic address when this occurrence occupies a supported declaration slot.
    /// </summary>
    public SemanticAddress? Address { get; init; }

    /// <summary>
    /// Gets an existing catalog assignment, never an invented identity for an unsupported construct.
    /// </summary>
    public SemanticId? SemanticId { get; init; }

    /// <summary>
    /// Gets an existing event contract assignment, when present.
    /// </summary>
    public EventContractId? EventContractId { get; init; }
}

/// <summary>
/// Indexes every original typed syntax occurrence, including each document root.
/// Handles are snapshot-local and must not be persisted as semantic identities.
/// </summary>
public sealed class WorkspaceSyntaxIndex
{
    static readonly ConditionalWeakTable<ScreenplayWorkspace, WorkspaceSyntaxIndex> _indexes = [];

    // Retain the original typed-property traversal order, but let the wire descriptors
    // decide membership and names (including the reserved kind/syntaxKind distinction).
    static readonly Dictionary<Type, SyntaxMember[]> _children = SyntaxKinds.All.ToDictionary(
        descriptor => descriptor.Type,
        descriptor => descriptor.Type.GetProperties()
            .Join(descriptor.Members, property => property.Name, member => member.Property.Name, (_, member) => member)
            .Where(member => typeof(SyntaxNode).IsAssignableFrom(member.Type) ||
                (member.ElementType is not null && typeof(SyntaxNode).IsAssignableFrom(member.ElementType)))
            .ToArray());

    readonly IReadOnlyDictionary<WorkspaceNodeHandle, WorkspaceSyntaxEntry> _handles;
    readonly IReadOnlyDictionary<string, PlacedPlayDocument> _placements;

    WorkspaceSyntaxIndex(ScreenplayWorkspace workspace, ImmutableArray<WorkspaceSyntaxEntry> entries, ImmutableArray<Diagnostic> diagnostics, IReadOnlyDictionary<string, PlacedPlayDocument> placements, CommandStreamCandidates candidates, ImmutableArray<WorkspaceDocument> unparsedDocuments)
    {
        Workspace = workspace;
        _placements = placements;
        UnparsedDocuments = unparsedDocuments;
        StreamCandidates = candidates;
        Entries = entries;
        Diagnostics = diagnostics;
        RepairableDiagnostics = [.. diagnostics.Concat(workspace.Compilation.Diagnostics).Distinct()];
        RepairableDiagnosticSet = RepairableDiagnostics.ToHashSet();
        _handles = entries.ToDictionary(entry => entry.Handle);
        var applications = entries.Select(entry => entry.Node).OfType<ApplicationSyntax>()
            .Select(application => new CompilationResult<ApplicationSyntax>(application, [])).ToArray();
        Productions = new(PlayFolderMerge.Merge(applications).Value!);
    }

    /// <summary>
    /// Gets original occurrences in stable document and typed member traversal order.
    /// </summary>
    public ImmutableArray<WorkspaceSyntaxEntry> Entries { get; }

    /// <summary>
    /// Gets parser diagnostics. Erroneous documents are not indexed as editable syntax except
    /// fully retained command stream/property ambiguity candidates and repairable one-line interaction alternatives.
    /// </summary>
    public ImmutableArray<Diagnostic> Diagnostics { get; }

    /// <summary>
    /// Gets documents whose import placement is unresolved. They have no indexed semantic owner or identity.
    /// Repair their conflicting or cyclic imports before selecting handlers or editing their AST.
    /// </summary>
    public ImmutableArray<WorkspaceDocument> UnresolvedPlacementDocuments =>
        [.. Workspace.Documents.Where(document => !_placements[document.Path.Value].IsPlacementResolved)];

    /// <summary>
    /// Gets documents that do not parse completely, including retained repair candidates.
    /// No new container identities can be assigned until all documents parse and place.
    /// </summary>
    public ImmutableArray<WorkspaceDocument> UnparsedDocuments { get; }

    /// <summary>
    /// Gets parser and compilation diagnostics for revision-bound repair discovery, preserving distinct messages.
    /// </summary>
    public ImmutableArray<Diagnostic> RepairableDiagnostics { get; }

    internal ScreenplayWorkspace Workspace { get; }

    internal AuthoringProductionResolver Productions { get; }

    internal CommandStreamCandidates StreamCandidates { get; }

    internal IReadOnlySet<Diagnostic> RepairableDiagnosticSet { get; }

    /// <summary>
    /// Creates an index from exact source without requiring ESM binding.
    /// </summary>
    /// <param name="workspace">The original workspace.</param>
    /// <returns>The original occurrence index, parser diagnostics, and separate repair-discovery diagnostics.</returns>
    public static WorkspaceSyntaxIndex Create(ScreenplayWorkspace workspace)
    {
        var entries = ImmutableArray.CreateBuilder<WorkspaceSyntaxEntry>();
        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        var unparsed = ImmutableArray.CreateBuilder<WorkspaceDocument>();
        var semantics = workspace.IdentityCatalog.Semantics.ToDictionary(assignment => assignment.Address, assignment => assignment.Id);
        var events = workspace.IdentityCatalog.EventContracts.ToDictionary(assignment => assignment.Address, assignment => assignment.Id);

        // Use the same roots, source and placement resolution as workspace compilation. Index each
        // original tree once, never the merged application; structural handles remain document-local.
        var texts = workspace.Documents.ToDictionary(document => document.Path.Value, document => document.Text, StringComparer.Ordinal);
        var compiler = new ScreenplayCompiler();
        var (placed, importDiagnostics) = PlayImports.Resolve(texts.Keys, new InMemoryPlayDocumentSource(texts), compiler.Languages);
        var placements = placed.ToDictionary(document => document.Path, StringComparer.Ordinal);
        diagnostics.AddRange(importDiagnostics);
        var candidates = ((ICommandStreamCandidateParser)compiler).CaptureCandidates(placed.Where(document => document.IsPlacementResolved)
            .Select(document => (SourceLineSplitter.Split(document.Source, path: document.Path), document.Placement)));
        var parsedDocuments = new List<(WorkspaceDocument Document, CompilationResult<ApplicationSyntax> Parsed)>();
        foreach (var document in workspace.Documents)
        {
            var placement = placements[document.Path.Value];
            if (!placement.IsPlacementResolved) continue;
            parsedDocuments.Add((document, compiler.ParseWithCandidates(document.Text, document.Path.Value, placement.Placement, candidates)));
        }

        // A read model's 'sink <Name>' line names a sink that may be declared in another document, so each document is
        // resolved against the sinks of the whole workspace, as the merged compilation resolves it.
        var sinks = parsedDocuments.SelectMany(entry => entry.Parsed.Value?.Sinks ?? []).Select(sink => sink.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var (document, original) in parsedDocuments)
        {
            var parsed = WorkspaceSinks.Resolve(original, sinks);
            diagnostics.AddRange(parsed.Diagnostics);
            if (!parsed.Success) unparsed.Add(document);
            if (parsed.Value is not null && (parsed.Success || parsed.Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error || diagnostic.Code == DiagnosticCodes.AmbiguousCommandStream || diagnostic.Code == DiagnosticCodes.InlineInteractionAlternative || diagnostic.Code == DiagnosticCodes.CaptureEventsRecordFixture || diagnostic.Code == DiagnosticCodes.ExplicitProducesTargetsRequired || WorkspaceTypeNameRepairs.CanRetain(parsed.Value, diagnostic))))
            {
                Visit(parsed.Value, new(workspace.Revision, document.Id, string.Empty), null, null, null, [], workspace.IdentityCatalog.Application, semantics, events, entries);
            }
        }

        return new(workspace, entries.ToImmutable(), diagnostics.ToImmutable(), placements, candidates, unparsed.ToImmutable());
    }

    /// <summary>
    /// Finds an exact original occurrence, including its revision and document identity.
    /// </summary>
    /// <param name="handle">The snapshot handle.</param>
    /// <returns>The entry, or null for an unknown or stale handle.</returns>
    public WorkspaceSyntaxEntry? Find(WorkspaceNodeHandle handle) => _handles.GetValueOrDefault(handle);

    /// <summary>
    /// Gets the index of a workspace revision, built once and shared by the internal steps that only read it.
    /// </summary>
    /// <remarks>
    /// Its nodes must never be handed to a caller or compared by reference with caller-supplied nodes; authoring
    /// infers lineage partly from node identity, so those steps use a fresh <see cref="Create"/> instead.
    /// </remarks>
    /// <param name="workspace">The workspace revision.</param>
    /// <returns>The shared occurrence index.</returns>
    internal static WorkspaceSyntaxIndex Shared(ScreenplayWorkspace workspace) => _indexes.GetValue(workspace, Create);

    internal static ImmutableArray<WorkspaceSyntaxEntry> ForSyntax(ApplicationSyntax syntax, SemanticIdentityCatalog catalog)
    {
        var entries = ImmutableArray.CreateBuilder<WorkspaceSyntaxEntry>();
        Visit(
            syntax,
            new(default, default, string.Empty),
            null,
            null,
            null,
            [],
            catalog.Application,
            catalog.Semantics.ToDictionary(assignment => assignment.Address, assignment => assignment.Id),
            catalog.EventContracts.ToDictionary(assignment => assignment.Address, assignment => assignment.Id),
            entries);
        return entries.ToImmutable();
    }

    // Read traversal does not confer edit eligibility, semantic identities or resolved placement.
    internal static ImmutableArray<WorkspaceSyntaxEntry> PhysicalEntries(ApplicationSyntax syntax, ScreenplayWorkspace workspace, WorkspaceDocument document)
    {
        var entries = ImmutableArray.CreateBuilder<WorkspaceSyntaxEntry>();
        Visit(syntax, new(workspace.Revision, document.Id, string.Empty), null, null, null, [], workspace.IdentityCatalog.Application, new Dictionary<SemanticAddress, SemanticId>(), new Dictionary<SemanticAddress, EventContractId>(), entries);
        return entries.ToImmutable();
    }

    internal SliceSyntax? OwningSlice(WorkspaceSyntaxEntry entry)
    {
        for (var current = entry; current is not null; current = current.Parent is { } parent ? Find(parent) : null)
        {
            if (current.Node is SliceSyntax slice) return slice;
        }

        return null;
    }

    internal PlayPlacement Placement(WorkspaceDocument document) => _placements[document.Path.Value].IsPlacementResolved
        ? _placements[document.Path.Value].Placement
        : throw new InvalidWorkspaceAuthoring($"UnresolvedPlacement: repair conflicting or cyclic imports for '{document.Path}' before editing its syntax.");

    static void Visit(
        SyntaxNode node,
        WorkspaceNodeHandle handle,
        WorkspaceSyntaxEntry? parent,
        string? member,
        int? index,
        ImmutableArray<WorkspaceSyntaxEntry> ancestors,
        ApplicationIdentity application,
        IReadOnlyDictionary<SemanticAddress, SemanticId> semantics,
        IReadOnlyDictionary<SemanticAddress, EventContractId> events,
        ImmutableArray<WorkspaceSyntaxEntry>.Builder entries,
        IReadOnlyDictionary<string, int>? standaloneEventCounts = null)
    {
        if (node is SliceSyntax slice)
        {
            standaloneEventCounts = slice.Events.GroupBy(@event => @event.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        }

        var address = WorkspaceSyntaxAddresses.Address(node, member, ancestors, application, standaloneEventCounts);
        var entry = new WorkspaceSyntaxEntry
        {
            Handle = handle,
            Parent = parent?.Handle,
            Member = member,
            Index = index,
            Node = node,
            Address = address,
            SemanticId = address is not null && semantics.TryGetValue(address, out var semanticId) ? semanticId : null,
            EventContractId = address is not null && events.TryGetValue(address, out var eventId) ? eventId : null
        };
        entries.Add(entry);
        var lineage = ancestors.Add(entry);
        foreach (var childMember in _children[node.GetType()])
        {
            var name = childMember.Name;
            var value = childMember.Property.GetValue(node);
            var path = $"{handle.Path}/{name}";
            if (value is SyntaxNode child)
            {
                Visit(child, handle with { Path = path }, entry, name, null, lineage, application, semantics, events, entries, standaloneEventCounts);
            }
            else if (value is IEnumerable children and not string)
            {
                var childIndex = 0;
                foreach (var item in children)
                {
                    if (item is SyntaxNode childNode)
                    {
                        Visit(childNode, handle with { Path = $"{path}/{childIndex}" }, entry, name, childIndex, lineage, application, semantics, events, entries, standaloneEventCounts);
                    }

                    childIndex++;
                }
            }
        }
    }
}
