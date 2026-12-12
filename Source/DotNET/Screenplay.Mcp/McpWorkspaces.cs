// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpWorkspaces
{
    readonly Dictionary<string, IMcpProposal> _proposals = new(StringComparer.Ordinal);
    readonly ConditionalWeakTable<IMcpProposal, McpStatePlan> _statePlans = [];
    readonly ConditionalWeakTable<IMcpProposal, McpRepairEvidence> _repairEvidence = [];
    readonly ConditionalWeakTable<IMcpProposal, McpRepairEvidence> _destinationEvidence = [];

    readonly McpRoot? _configuredRoot;
    readonly ISemanticBodyExecutionProviderFactory? _bodyProvider;
    readonly CancellationToken _cancellationToken;
    McpRoot? _root;
    McpDirectoryIdentity.Snapshot? _clientRoot;
    McpDirectoryIdentity.Snapshot? _clientModelRoot;
    ScreenplayWorkspace? _workspace;
    byte[]? _stateBytes;
    McpRootBindingConflict? _rootBindingConflict;
    ImmutableArray<string> _discoveredRootPaths = [];

    internal McpWorkspaces(McpRoot? root = null, ISemanticBodyExecutionProviderFactory? provider = null, CancellationToken cancellationToken = default)
    {
        _bodyProvider = provider;
        _cancellationToken = cancellationToken;
        _configuredRoot = root;
        _root = root;
    }

    // Deterministic specs can interrupt between validation and retention, or staging and installation.
    internal Action? BeforeStore { get; set; }
    internal Action? BeforeInstall { get; set; }

    // Deterministic specs can change competing metadata after the verified disk outcome, before status refresh.
    internal Action? AfterApply { get; set; }

    // The client roots a host advertises through the MCP roots capability; empty until the host answers.
    internal ImmutableArray<string> ClientRoots { get; set; } = [];

    // The working directory a dynamic server falls back to when it binds no root itself; specs replace it.
    internal string? CurrentDirectoryHint { get; set; }

    // The Documents directory holding the per-user Screenplay folder; null means the current user's; specs replace it.
    internal string? DocumentsDirectoryHint { get; set; }

    // Whether the server was started without a fixed root and chooses one per workspace.
    internal bool DynamicRoot => _configuredRoot is null;

    // The path of a root bound from a single client root, null when unbound or chosen by path.
    internal string? ClientDerivedRootPath => _clientRoot?.Path;

    // The bound root. A dynamic server binds its default root the first time any tool needs one, so no tool
    // has to be preceded by open-workspace.
    McpRoot Root => _root ?? BindDefaultRoot();

    internal McpRoot ReadRoot() => Root;

    internal object Open(JsonElement arguments)
    {
        BindOpeningRoot(arguments);

        var serialized = McpJson.OptionalString(arguments, "workspaceJson");
        RefusePendingWorkspace();
        var persisted = new McpManagedFiles(Root).Read(McpState.FileName);
        var state = persisted is null ? null : McpState.Deserialize(persisted);
        var name = McpJson.OptionalString(arguments, "applicationName") ?? state?.ApplicationName ?? Root.ApplicationName;
        if (state is not null && name != state.ApplicationName)
        {
            throw new McpFailure("IdentityStateConflict: applicationName differs from the persisted application. Reopen without overriding its name.");
        }

        var candidate = serialized is null
            ? state?.Open(Root) ?? OpenFromDisk(Root, name)
            : McpAttachmentContents.Refresh(Root, McpWorkspaceTransport.Restore(serialized));
        VerifyPersistedIdentities(persisted, candidate, importing: serialized is not null);

        Root.Verify(candidate);
        new McpManagedFiles(Root).Verify(McpState.FileName, persisted);
        RefusePendingWorkspace();
        _ = McpWorkspaceTransport.ExportBytes(candidate);
        var result = McpJson.ToolResult(WithRootBindingConflict(WithReleaseBaselineStatus(WithNotes(McpWorkspaceTransport.Describe(candidate, McpJson.Boolean(arguments, "includeContent")), candidate), candidate)));
        _workspace = candidate;
        _stateBytes = persisted;
        _proposals.Clear();
        _statePlans.Clear();
        return result;
    }

    internal object Propose(JsonElement arguments, bool expand)
    {
        var workspace = Current();
        var expectedRevision = WorkspaceRevision.Parse(McpJson.RequiredString(arguments, "expectedRevision"));
        var expectedCatalogRevision = CatalogRevision.Parse(McpJson.RequiredString(arguments, "expectedCatalogRevision"));
        if (expectedRevision != workspace.Revision || expectedCatalogRevision != workspace.IdentityCatalog.Revision)
        {
            var stale = workspace.Propose(new() { ExpectedRevision = expectedRevision, ExpectedCatalogRevision = expectedCatalogRevision });
            return McpJson.ToolResult(new { success = false, failureKind = "StaleRevision", stale.Conflicts, stale.Diagnostics }, true);
        }

        Root.Verify(workspace);
        var request = new WorkspaceTransactionRequest
        {
            ExpectedRevision = expectedRevision,
            ExpectedCatalogRevision = expectedCatalogRevision,
            Operations = expand ? McpLayout.Expand(workspace, McpJson.OptionalString(arguments, "layout") ?? "slice") : McpWorkspaceOperations.Read(arguments),
            SemanticRenames = McpIdentityChanges.SemanticRenames(arguments),
            EventRenames = McpIdentityChanges.EventRenames(arguments),
            RetiredSemanticAddresses = McpIdentityChanges.RetiredSemanticAddresses(arguments),
            RetiredEventAddresses = McpIdentityChanges.RetiredEventAddresses(arguments)
        };
        var transaction = workspace.Propose(request);
        if (!transaction.Success)
        {
            return McpJson.ToolResult(new { success = false, failureKind = "ProposalRejected", transaction.Conflicts, identityMigrationIssues = transaction.Conflicts.SelectMany(conflict => conflict.IdentityMigrationIssues).Select(issue => issue.Describe()), transaction.Diagnostics }, true);
        }

        return Store(new McpProposal(workspace, transaction), arguments, expand);
    }

    internal object Apply(JsonElement arguments)
    {
        var workspace = CheckedCurrent(arguments);
        var proposal = Proposal(arguments);
        if (McpJson.RequiredString(arguments, "expectedCatalogRevision") != workspace.IdentityCatalog.Revision.ToString() ||
            proposal.Before.Revision != workspace.Revision || proposal.Before.IdentityCatalog.Revision != workspace.IdentityCatalog.Revision)
        {
            throw new McpFailure("StaleRevision: workspace or catalog revision no longer matches the proposal.") { FailureKind = "StaleRevision" };
        }

        VerifyNotesPlan(proposal);
        VerifyBaselinePlan(proposal, arguments);
        var statePlan = StatePlan(proposal);
        var includeContent = McpJson.Boolean(arguments, "includeContent");
        var beforeDescription = JsonSerializer.SerializeToElement(McpWorkspaceTransport.Describe(workspace, includeContent), McpJson.Options);
        var afterDescription = JsonSerializer.SerializeToElement(McpWorkspaceTransport.Describe(proposal.Workspace, includeContent), McpJson.Options);
        _repairEvidence.TryGetValue(proposal, out var evidence);
        _destinationEvidence.TryGetValue(proposal, out var destinationEvidence);
        var previousConflict = _rootBindingConflict;
        var result = new McpDisk(Root).Apply(
            proposal,
            statePlan,
            () =>
            {
                BeforeInstall?.Invoke();
                RefuseCompetingPending();
                VerifyNotesPlan(proposal);
                VerifyBaselinePlan(proposal, arguments);
                evidence?.Verify(Root, proposal);
                if (destinationEvidence is not null)
                {
                    Root.Verify(proposal.Before);
                    new McpManagedFiles(Root).Verify(McpState.FileName, statePlan.Before);
                    destinationEvidence.Verify(Root, proposal);
                }
            },
            destinationEvidence?.OperationId ?? evidence?.OperationId);
        if (result.Success)
        {
            // Commit the verified disk outcome to the session before any further inspection can fail.
            _workspace = proposal.Workspace;
            _stateBytes = statePlan.After;
            _proposals.Clear();
            _statePlans.Clear();
        }

        var metadataProblem = RefreshApplyMetadata(result, proposal, evidence ?? destinationEvidence, previousConflict);
        var response = new
        {
            result.Success,
            result.Status,
            failureKind = result.FailureKind,
            result.Recovery,
            result.PlannedChanges,
            result.InstalledDocuments,
            metadataProblem,
            validation = proposal.Validation,
            referencePolicy = DescribeReferencePolicy(proposal),
            workspace = result.Success ? afterDescription : beforeDescription
        };
        return McpJson.ToolResult(WithRootBindingConflict(response), !result.Success, enforceBudget: false);
    }

    // Explicit bindings do not depend on the roots offered by the host.
    internal void CheckClientRootBinding()
    {
        if (_clientRoot is not { } offered || _clientModelRoot is not { } model || _root is null ||
            (MatchesDirectory(model, () => _root) && ClientRoots.Any(uri => MatchesDirectory(offered, () => RootFromClientUri(uri)))))
        {
            return;
        }

        _root = null;
        _clientRoot = null;
        _clientModelRoot = null;
        _rootBindingConflict = null;
        _discoveredRootPaths = [];
        _workspace = null;
        _stateBytes = null;
        _proposals.Clear();
        _statePlans.Clear();
    }

    internal object WithRootBindingConflict(object value)
    {
        if (_rootBindingConflict is null)
        {
            return value;
        }

        var description = JsonSerializer.SerializeToElement(value, McpJson.Options);
        var properties = description.EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal);
        properties.Add("rootBindingConflict", JsonSerializer.SerializeToElement(_rootBindingConflict, McpJson.Options));
        if (properties.TryGetValue("message", out var message) && message.ValueKind == JsonValueKind.String)
        {
            properties["message"] = JsonSerializer.SerializeToElement($"{message.GetString()} {_rootBindingConflict.Message}");
        }

        return properties;
    }

    internal void RefusePendingWorkspace()
    {
        RefuseCompetingPending();
        McpRecoveryJournal.RefusePending(Root);
    }

    static bool MatchesDirectory(McpDirectoryIdentity.Snapshot expected, Func<McpRoot> admit)
    {
        try
        {
            return expected.Matches(McpDirectoryIdentity.Capture(admit()));
        }
        catch (Exception failure) when (failure is McpFailure or IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Unreadable or inadmissible entries cannot keep a binding alive.
            return false;
        }
    }

    static void RequireCompilable(IMcpProposal proposal, ScreenplayWorkspace candidate)
    {
        // The rejection carries the exact diagnostics so a caller can correct the candidate instead of guessing.
        var analysis = McpWorkspaceAnalysis.For(candidate);
        if (!proposal.Accepted || !analysis.Source.Compilation.Success)
        {
            var issues = string.Join(" | ", analysis.Source.Compilation.Diagnostics.Concat(candidate.Compilation.Diagnostics)
                .Select(diagnostic => $"{diagnostic.Code} {diagnostic.Location.Line}:{diagnostic.Location.Column} {diagnostic.Message}")
                .Take(8));
            throw new McpFailure($"Candidate compilation failed; no proposal was created. {(issues.Length == 0 ? "No diagnostics were reported." : issues)}");
        }
    }

    static void VerifyPersistedIdentities(byte[]? persisted, ScreenplayWorkspace candidate, bool importing)
    {
        if (persisted is not null && !McpManagedFiles.Equal(persisted, McpState.Serialize(candidate)) &&
            (importing || !McpState.MatchesMaterialization(persisted, candidate)))
        {
            throw new McpFailure("IdentityImportConflict: workspaceJson cannot replace a different persisted identity catalog or document mapping.");
        }
    }

    static string? DescribeReferencePolicy(IMcpProposal proposal) =>
        proposal is McpAuthoringProposal authored ? authored.ReferencePolicy.ToString() : null;

    static string ProposalReviewGuidance(IMcpProposal proposal, bool layout) =>
        (layout && WorkspaceTimelineRepairs.Timeline(proposal.Before).Root is null ? "No ordering root was found; path order was used. " : string.Empty) +
        "Use read-proposal to inspect the complete plan, any dropped comments, and exact before/after bytes before apply.";

    static object? DescribeMove(WorkspaceMoveReport? report) => report is null ? null : new
    {
        identityMigrations = report.IdentityMigrations.Select(migration => new { migration.Domain, migration.Id, previousAddress = McpSemanticAddresses.Describe(migration.PreviousAddress), currentAddress = McpSemanticAddresses.Describe(migration.CurrentAddress) }),
        report.Retired,
        report.ReferenceRepairs,
        report.FragmentsMoved,
        specificationsCarried = report.SpecificationsCarried.Select(McpSemanticAddresses.Describe)
    };

    static McpRoot RootFromClientUri(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !string.Equals(parsed.Scheme, "file", StringComparison.OrdinalIgnoreCase))
        {
            throw new McpFailure($"A client root must be a file URI: '{uri}'.");
        }

        return new McpRoot(Uri.UnescapeDataString(parsed.AbsolutePath));
    }

    // A shallow, bounded check: .play files at the top or one level down, or an existing identity-state folder.
    static bool LooksLikeScreenplayRoot(string directory)
    {
        if (Directory.Exists(Path.Combine(directory, ".screenplay")) || Directory.EnumerateFiles(directory, "*.play").Any())
        {
            return true;
        }

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            var name = Path.GetFileName(child);
            if (name.Equals(".git", StringComparison.Ordinal) || name.Equals(".ai-work", StringComparison.Ordinal) ||
                name.Equals("bin", StringComparison.OrdinalIgnoreCase) || name.Equals("obj", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("node_modules", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (Directory.EnumerateFiles(child, "*.play").Any())
            {
                return true;
            }
        }

        return false;
    }

    static (bool HasState, bool HasJournal) StateAt(string directory)
    {
        McpManagedFiles.CheckExisting(directory);
        var metadata = Path.Combine(directory, ".screenplay");
        McpManagedFiles.CheckExisting(metadata);
        var identities = Path.Combine(metadata, McpState.FileName);
        var journal = Path.Combine(metadata, McpRecoveryJournal.FileName);
        McpManagedFiles.CheckExisting(identities);
        McpManagedFiles.CheckExisting(journal);
        if (File.Exists(metadata) || Directory.Exists(identities) || Directory.Exists(journal))
        {
            throw new McpFailure($"MetadataPathConflict: '{metadata}' must be a directory and its identities.json and pending.json entries must be files.");
        }

        var hasJournal = File.Exists(journal);

        return (File.Exists(identities) || hasJournal, hasJournal);
    }

    string? RefreshApplyMetadata(McpDiskResult result, IMcpProposal proposal, McpRepairEvidence? pinnedEvidence, McpRootBindingConflict? previousConflict)
    {
        try
        {
            if (result.Success)
            {
                RefreshAppliedWorkspace(proposal, pinnedEvidence);
            }

            _ = RefreshRootBindingConflict();
            return null;
        }
        catch (Exception failure) when (failure is McpFailure or IOException or UnauthorizedAccessException)
        {
            // A failed status inspection does not turn a verified apply into an unknown write outcome.
            _rootBindingConflict = previousConflict;
            return failure.Message;
        }
    }

    void RefreshAppliedWorkspace(IMcpProposal proposal, McpRepairEvidence? pinnedEvidence)
    {
        if (_clientModelRoot is { PhysicalIdentity: null })
        {
            // The first successful apply can materialize a previously missing model directory.
            _clientModelRoot = McpDirectoryIdentity.Capture(Root);
        }

        AfterApply?.Invoke();
        if (pinnedEvidence is null)
        {
            _workspace = McpAttachmentContents.Refresh(Root, proposal.Workspace);
        }
    }

    // A host root is the project the user works in, not necessarily the folder holding the model.
    McpRoot ProjectRootFromClientUri(string uri)
    {
        var project = RootFromClientUri(uri);
        _ = StateAt(project.DirectoryPath);
        var discovered = McpModelLocation.Project(project.DirectoryPath);
        var paths = new List<string>();
        for (var directory = discovered; directory is not null; directory = Path.GetDirectoryName(directory))
        {
            paths.Add(directory);
            if (string.Equals(Path.TrimEndingDirectorySeparator(directory), Path.TrimEndingDirectorySeparator(project.DirectoryPath), StringComparison.Ordinal))
            {
                break;
            }
        }

        // Check the entire path, even after finding state, so competing journals cannot be bypassed.
        paths.Reverse();
        var states = paths.Select(path => (Path: path, State: StateAt(path))).ToArray();
        var stateRoots = states.Where(entry => entry.State.HasState).Select(entry => entry.Path).ToImmutableArray();
        var pendingRoots = states.Where(entry => entry.State.HasJournal).Select(entry => entry.Path).ToImmutableArray();
        var selectedPath = stateRoots.IsEmpty ? discovered : stateRoots[0];
        var selected = new McpRoot(selectedPath);
        _discoveredRootPaths = [.. paths];
        _rootBindingConflict = stateRoots.Length < 2 ? null : new(selected.DirectoryPath, stateRoots, pendingRoots);

        return selected;
    }

    ImmutableArray<string> RefreshRootBindingConflict()
    {
        var root = Root;
        var states = _discoveredRootPaths.Select(path => (Path: path, State: StateAt(path))).ToArray();
        var stateRoots = states.Where(entry => entry.State.HasState).Select(entry => entry.Path).ToImmutableArray();
        var pendingRoots = states.Where(entry => entry.State.HasJournal).Select(entry => entry.Path).ToImmutableArray();
        _rootBindingConflict = stateRoots.Length < 2 ? null : new(root.DirectoryPath, stateRoots, pendingRoots);

        return pendingRoots;
    }

    void RefuseCompetingPending()
    {
        var pendingRoots = RefreshRootBindingConflict().Where(path => !string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(Root.DirectoryPath), StringComparison.Ordinal)).ToArray();
        if (pendingRoots.Length > 0)
        {
            throw new McpFailure($"PendingOperation: bound root '{Root.DirectoryPath}' overlaps pending .screenplay/pending.json journals at {string.Join(", ", pendingRoots.Select(path => $"'{path}'"))}. Opening, reads and writes are refused. Inspect workspace-state, then open each competing root with an explicit path before recovering its journal.") { FailureKind = "PendingOperation" };
        }
    }

    object Store(IMcpProposal proposal, JsonElement arguments, bool layout = false)
    {
        BeforeStore?.Invoke();
        RefusePendingWorkspace();
        (proposal, var evidence, var destinationEvidence) = PrepareProposal(proposal, arguments);
        var candidate = proposal.Workspace;
        VerifyCandidatePaths(candidate);

        RequireCompilable(proposal, candidate);
        var baselinePlan = PlanBaseline(proposal, arguments);
        if (BaselineRefusal(proposal, candidate, baselinePlan) is { } refusal)
        {
            return refusal;
        }

        if (_proposals.Count >= 16)
        {
            throw new McpFailure("The session already holds 16 proposals. Discard a proposal or reopen the workspace.") { FailureKind = "LimitExceeded" };
        }

        _ = McpWorkspaceTransport.ExportBytes(candidate);
        var includeContent = McpJson.Boolean(arguments, "includeContent");
        var id = Guid.NewGuid().ToString("N");
        var statePlan = new McpStatePlan(_stateBytes, McpState.Serialize(candidate));
        var introducedErrors = McpIntroducedErrors.Between(proposal.Before, candidate);
        var notesImpact = NotesImpact(proposal);
        var authoringDiagnostics = McpProposalSummary.AuthoringDiagnostics(proposal);
        var droppedCommentCount = WorkspaceDroppedComments.In(proposal.WritePlan).Length;
        var summary = McpProposalSummary.Text(id, proposal, droppedCommentCount, introducedErrors.Count);
        var result = new
        {
            success = true,
            proposalId = id,
            repairEvidence = evidence,
            releaseBaselineRevision = baselinePlan.Read.Revision,
            eventRename = EventRenameReport(proposal),
            validation = proposal.Validation,
            referencePolicy = DescribeReferencePolicy(proposal),
            before = McpWorkspaceTransport.Describe(proposal.Before, includeContent),
            after = McpWorkspaceTransport.Describe(candidate, includeContent),
            moveReport = proposal is McpAuthoringProposal moved ? DescribeMove(moved.Result.MoveReport) : null,
            property = DescribeProperty(proposal),
            eventPinWarnings = EventPinWarnings(candidate),
            orphanedNotes = notesImpact.OrphanedNotes,
            notes = notesImpact.Notes,
            changeCount = proposal.WritePlan.Entries.Length,
            stateChange = statePlan.Describe(),
            authoringDiagnosticCount = authoringDiagnostics.Length,
            authoringDiagnosticSeverities = McpProposalSummary.Severities(authoringDiagnostics),
            authoringDiagnosticNote = "authoringDiagnosticCount counts checks run while proposing (printing, parsing, placement and references), including notices such as PLAY0288 canonical printing. after.readiness counts diagnostics of the resulting source alone. Page them with read-proposal view=diagnostics.",
            droppedCommentCount,
            canonicalizedSource = authoringDiagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.AuthoringSourceNormalization),
            changes = includeContent ? proposal.WritePlan.Entries.Select(DescribeChange) : null,
            introducedExecutableErrors = introducedErrors,
            executableGuidance = introducedErrors.Count == 0 ? null : McpIntroducedErrors.Guidance,
            review = ProposalReviewGuidance(proposal, layout),
            summary
        };
        var response = McpJson.ToolResult(result, summary: summary);
        _proposals.Add(id, proposal);
        _statePlans.Add(proposal, statePlan);
        _baselinePlans.Add(proposal, baselinePlan);
        if (evidence is not null) _repairEvidence.Add(proposal, evidence);
        if (destinationEvidence is not null) _destinationEvidence.Add(proposal, destinationEvidence);
        return response;
    }

    (IMcpProposal Proposal, McpRepairEvidence? Evidence, McpRepairEvidence? DestinationEvidence) PrepareProposal(IMcpProposal proposal, JsonElement arguments)
    {
        var pinned = McpJson.Boolean(arguments, "pinRepairEvidence");
        var evidence = pinned ? McpRepairEvidence.Pin(Root, proposal) : null;
        McpRepairEvidence? destinationEvidence = null;
        if (proposal is McpAuthoringProposal { Result.ProductionDestinationReport: not null })
        {
            Root.Verify(proposal.Before);
            new McpManagedFiles(Root).Verify(McpState.FileName, _stateBytes);
            destinationEvidence = McpRepairEvidence.Pin(Root, proposal, requirePhysicalSeparation: true);
        }

        if (!pinned && destinationEvidence is null)
        {
            proposal = RefreshProposal(proposal);
        }

        return (proposal, evidence, destinationEvidence);
    }

    void VerifyCandidatePaths(ScreenplayWorkspace candidate)
    {
        McpRoot.CheckDocuments(candidate.Documents);
        foreach (var document in candidate.Documents)
        {
            _ = Root.PathFor(document.Path);
        }
    }

    void BindOpeningRoot(JsonElement arguments)
    {
        // A dynamic server chooses its root here: an explicit path wins, then a single client root,
        // then the working directory when it already holds Screenplay source. A configured root admits its Git worktrees.
        var requestedPath = McpJson.OptionalString(arguments, "path");
        if (requestedPath is not null)
        {
            var requestedRoot = ResolveRequestedRoot(requestedPath);
            if (_configuredRoot is not null)
            {
                BindRoot(requestedRoot);
            }
            else
            {
                _clientRoot = null;
                _clientModelRoot = null;
                _rootBindingConflict = null;
                _discoveredRootPaths = [];
                BindRoot(requestedRoot);
            }
        }
        else if (_root is null)
        {
            BindDefaultRoot();
        }
    }

    void BindRoot(McpRoot candidate)
    {
        if (_root?.Exists == true && _root.SamePath(candidate))
        {
            return;
        }

        _root = candidate;
        _workspace = null;
        _stateBytes = null;
        _proposals.Clear();
        _statePlans.Clear();
    }

    McpRoot BindDefaultRoot()
    {
        var resolved = ResolveDefaultRoot();
        if (ClientRoots.Length == 1)
        {
            // The host's project and its discovered model directory need not be the same entry.
            var offered = McpDirectoryIdentity.Capture(RootFromClientUri(ClientRoots[0]));
            _clientModelRoot = McpDirectoryIdentity.Capture(resolved);
            _clientRoot = offered;
        }

        BindRoot(resolved);
        return resolved;
    }

    McpRoot ResolveDefaultRoot()
    {
        if (ClientRoots.Length == 1)
        {
            return ProjectRootFromClientUri(ClientRoots[0]);
        }

        if (ClientRoots.Length > 1)
        {
            throw new McpFailure(
                $"The client offers {ClientRoots.Length} roots; pass open-workspace with a path to choose one: {string.Join(", ", ClientRoots)}");
        }

        var directory = CurrentDirectoryHint ?? Environment.CurrentDirectory;
        if (LooksLikeScreenplayRoot(directory))
        {
            return new McpRoot(directory);
        }

        // No project and no model here: work in the user's own Screenplay folder, so a chat host with no workspace still works.
        return new McpRoot(McpModelLocation.User(DocumentsDirectoryHint), missingLevels: 2);
    }

    IMcpProposal RetainedProposal(JsonElement arguments)
    {
        var id = McpJson.RequiredString(arguments, "proposalId");
        if (!_proposals.TryGetValue(id, out var proposal))
        {
            throw new McpFailure("UnknownProposal: only an outstanding proposal from this connection can be used.") { FailureKind = "UnknownProposal" };
        }

        return proposal;
    }

    IMcpProposal Proposal(JsonElement arguments)
    {
        var id = McpJson.RequiredString(arguments, "proposalId");
        var proposal = RetainedProposal(arguments);
        var expectedEvidence = McpRepairEvidence.Expected(arguments);
        if (_repairEvidence.TryGetValue(proposal, out var evidence))
        {
            if (expectedEvidence is not null && expectedEvidence != evidence.BeforeRevision)
            {
                throw new McpFailure("The supplied revision does not identify the retained repair evidence.") { FailureKind = "RepairEvidenceDrift" };
            }

            Root.Verify(proposal.Before);
            evidence.Verify(Root, proposal);
            return proposal;
        }

        if (expectedEvidence is not null)
        {
            throw new McpFailure("The proposal has no pinned repair evidence.", -32602);
        }

        if (_destinationEvidence.TryGetValue(proposal, out var destinationEvidence))
        {
            Root.Verify(proposal.Before);
            new McpManagedFiles(Root).Verify(McpState.FileName, StatePlan(proposal).Before);
            destinationEvidence.Verify(Root, proposal);
            return proposal;
        }

        return RefreshRetainedProposal(id, proposal);
    }

    IMcpProposal RefreshRetainedProposal(string id, IMcpProposal proposal)
    {
        var refreshed = RefreshProposal(proposal);
        if (!ReferenceEquals(proposal, refreshed))
        {
            if (_statePlans.TryGetValue(proposal, out var plan))
            {
                _statePlans.Add(refreshed, plan);
            }

            if (_baselinePlans.TryGetValue(proposal, out var baselinePlan)) _baselinePlans.Add(refreshed, baselinePlan);
            _proposals[id] = refreshed;
        }

        return refreshed;
    }

    IMcpProposal RefreshProposal(IMcpProposal proposal)
    {
        var refreshed = McpAttachmentContents.Refresh(Root, proposal.Workspace, AttachmentRequest);
        if (ReferenceEquals(refreshed, proposal.Workspace))
        {
            return proposal;
        }

        return proposal switch
        {
            McpProposal strict => strict with { Transaction = strict.Transaction with { Workspace = refreshed } },
            McpAuthoringProposal authored => authored with { Result = authored.Result with { Workspace = refreshed, ExecutableReady = refreshed.Compilation.Success, ExecutableDiagnostics = [.. refreshed.Compilation.Diagnostics], PropertyReport = authored.Result.PropertyReport is { } report ? WorkspacePropertyReports.Readiness(authored.Before, refreshed, report) : null } },
            _ => proposal
        };
    }

    ScreenplayWorkspace CheckedCurrent(JsonElement arguments)
    {
        var workspace = Current();
        if (McpJson.RequiredString(arguments, "expectedRevision") != workspace.Revision.ToString())
        {
            throw new McpFailure("StaleRevision: reopen the workspace before continuing.") { FailureKind = "StaleRevision" };
        }

        Root.Verify(workspace);
        return workspace;
    }

    ScreenplayWorkspace Current()
    {
        RefusePendingWorkspace();
        var workspace = _workspace ?? throw new McpFailure("Open a workspace first.");
        new McpManagedFiles(Root).Verify(McpState.FileName, _stateBytes);
        var refreshed = McpAttachmentContents.Refresh(Root, workspace, AttachmentRequest);
        if (!ReferenceEquals(workspace, refreshed))
        {
            _workspace = refreshed;
        }

        return refreshed;
    }
}
