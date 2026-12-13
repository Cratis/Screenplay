// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

/// <summary>
/// Establishes explicit author-selected destinations, without guessing intent or claiming preservation.
/// </summary>
public static partial class WorkspaceProductionDestinationRepairs
{
    /// <summary>
    /// Lists original event occurrences requiring complete intent, not executable repair operations.
    /// </summary>
    /// <param name="workspace">The original source snapshot.</param>
    /// <returns>Discovery rows in command and authored production order.</returns>
    public static ImmutableArray<ProductionDestinationDescriptor> Discover(ScreenplayWorkspace workspace)
    {
        var index = WorkspaceSyntaxIndex.Create(workspace);
        if (!CompleteSource(index)) return [];

        return [.. index.Entries.Where(entry => entry.Node is CommandSyntax)
            .SelectMany(entry => Describe(index, entry))];
    }

    /// <summary>
    /// Validates a complete selection set in one fresh executable authoring transaction.
    /// </summary>
    /// <param name="workspace">The unchanged base snapshot.</param>
    /// <param name="subject">The containing command from discovery.</param>
    /// <param name="intent">The author's complete destination and route confirmations.</param>
    /// <param name="request">Expected revisions and explicit canonical formatting consent.</param>
    /// <returns>A complete candidate and routing report, or conflicts with no writable partial candidate.</returns>
    public static WorkspaceAuthoringResult Propose(ScreenplayWorkspace workspace, WorkspaceNodeHandle subject, ProductionDestinationIntent intent, WorkspaceAuthoringRequest request)
    {
        if (!HasCurrentRevisions(workspace, request))
        {
            return workspace.ProposeAuthoring(request with { Operations = [], Documents = [] });
        }

        return RequestRefusal(request) ?? ProposeDestinations(workspace, subject, intent, request);
    }

    static bool HasCurrentRevisions(ScreenplayWorkspace workspace, WorkspaceAuthoringRequest request) =>
        request.ExpectedRevision == workspace.Revision && request.ExpectedCatalogRevision == workspace.IdentityCatalog.Revision;

    static WorkspaceAuthoringResult? RequestRefusal(WorkspaceAuthoringRequest request)
    {
        if (request.Validation != WorkspaceAuthoringValidation.Executable)
        {
            return Refuse("Production destination intent requires whole-workspace Executable validation.");
        }

        if (request.Formatting != WorkspaceAuthoringFormatting.CanonicalizeTouchedDocuments)
        {
            return Refuse("Canonical formatting consent is required.", WorkspaceConflictKind.FormattingConsentRequired);
        }

        return HasAuxiliaryEdits(request) ? Refuse("Destination repair cannot include auxiliary edits or identity migrations.") : null;
    }

    static bool HasAuxiliaryEdits(WorkspaceAuthoringRequest request) =>
        !request.Operations.IsEmpty || !request.Documents.IsEmpty || HasIdentityMigrations(request);

    static bool HasIdentityMigrations(WorkspaceAuthoringRequest request) =>
        !request.SemanticRenames.IsEmpty || !request.EventRenames.IsEmpty ||
        !request.RetiredSemanticAddresses.IsEmpty || !request.RetiredEventAddresses.IsEmpty || !request.EventRevisionAdvancements.IsEmpty;

    static WorkspaceAuthoringResult ProposeDestinations(ScreenplayWorkspace workspace, WorkspaceNodeHandle subject, ProductionDestinationIntent intent, WorkspaceAuthoringRequest request)
    {
        var index = WorkspaceSyntaxIndex.Create(workspace);
        if (FindCommand(index, subject) is not { Address: { } address } commandEntry)
        {
            return Refuse("The command handle is stale, ambiguous, or lacks complete physical source evidence.");
        }

        var descriptors = Describe(index, commandEntry);
        if (descriptors.IsEmpty) return Refuse("No PLAY0470 occurrence addresses this command.");
        if (!HasCompleteIntent(intent, descriptors.Length))
        {
            return Refuse("Intent v1 requires exactly one non-null selection per event-production occurrence.");
        }

        return new DestinationRepair(index, address, descriptors, intent).Apply(workspace, request);
    }

    static WorkspaceSyntaxEntry? FindCommand(WorkspaceSyntaxIndex index, WorkspaceNodeHandle subject)
    {
        if (index.Find(subject) is not { Node: CommandSyntax, Address: { } address } entry || !CompleteSource(index))
        {
            return null;
        }

        return index.Entries.Count(candidate => address.Equals(candidate.Address)) == 1 ? entry : null;
    }

    static bool HasCompleteIntent(ProductionDestinationIntent intent, int count) =>
        intent.Version == 1 && !intent.Productions.IsDefault && intent.Productions.Length == count && CompleteSelections(intent.Productions, count);

    static bool CompleteSelections(ImmutableArray<ProductionDestinationSelection> selections, int count) =>
        selections.All(CompleteSelection) && selections.Select(selection => selection.Subject).Distinct().Count() == count;

    static bool CompleteSelection(ProductionDestinationSelection? selection) =>
        selection is { Subject: not null, For: not null, Route: not null };

    static ImmutableArray<ProductionDestinationDescriptor> Describe(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry entry)
    {
        if (entry.Node is not CommandSyntax command || entry.Parent is null || index.Find(entry.Parent)?.Node is not SliceSyntax slice) return [];
        var productions = EventProductions(index, entry.Handle, slice);
        var diagnostics = DestinationDiagnostics(index, productions);
        if (diagnostics.IsEmpty) return [];

        return [.. productions.Select(production =>
        {
            var produced = (ProducesSyntax)production.Node;
            var effective = produced.Stream ?? command.Stream;
            return new ProductionDestinationDescriptor(entry.Handle, diagnostics, production.Handle, produced.Event, produced.When, produced.For, produced.Stream, effective, ResolveRoute(index, effective));
        })];
    }

    static WorkspaceSyntaxEntry[] EventProductions(WorkspaceSyntaxIndex index, WorkspaceNodeHandle command, SliceSyntax slice) =>
        index.Entries.Where(production => production.Parent == command && production.Node is ProducesSyntax produced && index.Productions.IsEventProduction(produced, slice)).ToArray();

    static ImmutableArray<Diagnostic> DestinationDiagnostics(WorkspaceSyntaxIndex index, WorkspaceSyntaxEntry[] productions) =>
        [.. index.RepairableDiagnostics.Where(diagnostic => diagnostic.Code == DiagnosticCodes.ExplicitProducesTargetsRequired &&
            productions.Any(production => production.Location == diagnostic.Location))];

    static ProductionDestinationRoute? ResolveRoute(WorkspaceSyntaxIndex index, CommandStreamSyntax? route)
    {
        if (route is null) return new("Legacy");
        var sources = index.Entries.Where(entry => entry.Node is EventSourceSyntax source && source.Name == route.EventSource).ToArray();
        if (sources is not [var sourceEntry]) return null;
        var streams = index.Entries.Where(entry => entry.Parent == sourceEntry.Handle && entry.Node is EventStreamSyntax stream && stream.Name == route.Stream).ToArray();

        return streams is [var streamEntry] ? new("Named", sourceEntry.Handle, streamEntry.Handle) : null;
    }

    static bool CompleteSource(WorkspaceSyntaxIndex index) => index.UnresolvedPlacementDocuments.IsEmpty &&
        index.Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error || diagnostic.Code == DiagnosticCodes.ExplicitProducesTargetsRequired);

    static WorkspaceAuthoringResult Refuse(string message, WorkspaceConflictKind kind = WorkspaceConflictKind.InvalidOperation) => new() { Conflicts = [new() { Kind = kind, Message = message }] };
}
