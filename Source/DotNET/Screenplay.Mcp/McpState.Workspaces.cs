// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpWorkspaces
{
    internal object State(JsonElement arguments)
    {
        var view = McpJson.OptionalString(arguments, "view") ?? "status";
        if (view is not ("status" or "persisted" or "before" or "after"))
        {
            throw new McpFailure("State view must be status, persisted, before, or after.", -32602);
        }

        var (operation, conflict) = PendingRecovery();
        var pendingReason = operation is not null || conflict is not null
            ? "RecoveryRequired: resolve the interrupted operation before inspecting the model."
            : null;
        if (pendingReason is null) _ = RefreshRootBindingConflict();

        var proposalId = McpJson.OptionalString(arguments, "proposalId");
        var plan = PlanForState(arguments, proposalId, pendingReason is not null);
        var planMissing = proposalId is not null && plan is null;
        if (view != "status" && !planMissing)
        {
            return StatePage(view, plan, arguments);
        }

        var recovery = operation?.Status() ?? new { pending = pendingReason is not null, operationId = (string?)null, canRollback = false, conflict };
        return StateStatus(recovery, pendingReason, plan, planMissing);
    }

    internal object Recover(JsonElement arguments)
    {
        var operationId = McpJson.RequiredString(arguments, "operationId");
        var journal = McpRecoveryJournal.Load(Root) ?? throw new McpFailure("NoPendingOperation: there is no operation to roll back.");
        if (operationId != journal.Record.OperationId)
        {
            throw new McpFailure("PendingOperationChanged: inspect workspace-state before recovering this operation.");
        }

        try
        {
            new McpRecovery(Root, journal).Rollback();
        }
        catch (Exception exception)
        {
            var failure = new
            {
                success = false,
                status = "RecoveryRequired",
                failureKind = "RecoveryRequired",
                operationId,
                conflict = exception.Message,
                recovery = string.Equals((exception as McpFailure)?.FailureKind, McpRecovery.InstallationEvidenceMissing, StringComparison.Ordinal)
                    ? McpRecovery.InstallationEvidenceGuidance
                    : "Marker and remaining backups retained. Restore unexpected external files separately, inspect workspace-state, then explicitly retry rollback."
            };
            return McpJson.ToolResult(failure, true, enforceBudget: false);
        }

        _workspace = null;
        _stateBytes = null;
        _proposals.Clear();
        _statePlans.Clear();
        var result = new
        {
            success = true,
            status = "RolledBack",
            operationId,
            verifiedDocuments = journal.Before.Documents.Length,
            identityStateExists = journal.Record.BeforeState is not null,
            recovery = "Original source bytes and identity state verified. Reopen the workspace."
        };
        return McpJson.ToolResult(result, enforceBudget: false);
    }

    static object IdentityStatus(byte[]? bytes)
    {
        if (bytes is null)
        {
            return new { status = "Absent", conflict = (string?)null };
        }

        try
        {
            var state = McpState.Deserialize(bytes);
            return new
            {
                status = "Persisted",
                state.ApplicationName,
                applicationIdentity = state.Catalog.Application.ToString(),
                catalogRevision = state.Catalog.Revision.ToString(),
                documentCount = state.Mappings.Length
            };
        }
        catch (Exception exception)
        {
            return new { status = "Conflict", conflict = exception.Message };
        }
    }

    object StateStatus(object recovery, string? pendingReason, McpStatePlan? plan, bool planMissing)
    {
        var persisted = new McpManagedFiles(Root).Read(McpState.FileName);
        var status = new
        {
            exists = persisted is not null,
            path = ".screenplay/identities.json",
            stateRevision = McpStatePlan.Revision(persisted),
            byteCount = persisted?.Length ?? 0,
            identity = IdentityStatus(persisted),
            containerIdentities = ContainerIdentityStatus(persisted, pendingReason),
            recovery,
            stateChange = plan?.Describe()
        };
        var response = WithReleaseBaselineStatus(WithNotes(status, NotesApplication(persisted)), persisted, pendingReason);
        if (planMissing) response["stateChangeReason"] = "UnknownProposal: this connection has no retained identity state plan for the proposal.";
        return McpJson.ToolResult(WithRootBindingConflict(response));
    }

    McpStatePlan? PlanForState(JsonElement arguments, string? proposalId, bool pending)
    {
        if (proposalId is null) return null;
        if (!pending) return StatePlan(Proposal(arguments));

        return _proposals.TryGetValue(proposalId, out var proposal) && _statePlans.TryGetValue(proposal, out var plan) ? plan : null;
    }

    object StatePage(string view, McpStatePlan? plan, JsonElement arguments)
    {
        var bytes = view switch
        {
            "persisted" => new McpManagedFiles(Root).Read(McpState.FileName),
            "before" when plan is not null => plan.Before,
            "after" when plan is not null => plan.After,
            _ => throw new McpFailure($"The {view} view requires proposalId.", -32602)
        };
        var revision = McpStatePlan.Revision(bytes);
        if (McpJson.RequiredString(arguments, "expectedStateRevision") != revision)
        {
            throw new McpFailure("IdentityStateDrift: state pages must use the exact state revision reported by workspace-state or the proposal.");
        }

        return McpJson.ToolResult(new { exists = bytes is not null, stateRevision = revision, content = bytes is null ? null : McpPaging.Bytes(bytes, arguments, revision) });
    }

    object? ContainerIdentityStatus(byte[]? persisted, string? pendingReason)
    {
        if (pendingReason is not null) return new { unavailable = true, reason = pendingReason };

        try
        {
            var workspace = persisted is null ? _workspace ?? OpenFromDisk(Root, Root.ApplicationName) : McpState.Deserialize(persisted).OpenForReleaseBaselineCheck(Root);
            return McpWorkspaceTransport.ContainerIdentities(workspace);
        }
        catch (Exception exception) when (exception is McpFailure or IOException or UnauthorizedAccessException)
        {
            return new { unavailable = true, reason = exception.Message };
        }
    }

    ApplicationIdentity NotesApplication(byte[]? persisted)
    {
        if (_workspace is not null) return _workspace.IdentityCatalog.Application;
        try
        {
            return persisted is null ? ApplicationIdentity.Create(Root.ApplicationName) : McpState.Deserialize(persisted).Catalog.Application;
        }
        catch (McpFailure)
        {
            // IdentityStatus already reports the conflict; notes cannot hide that status.
            return ApplicationIdentity.Create(Root.ApplicationName);
        }
    }

    McpStatePlan StatePlan(IMcpProposal proposal) => _statePlans.TryGetValue(proposal, out var plan)
        ? plan : throw new McpFailure("UnknownProposal: no durable identity plan exists for this proposal.");

    (McpRecovery? Operation, string? Conflict) PendingRecovery()
    {
        var root = Root;
        try
        {
            var journal = McpRecoveryJournal.Load(root);
            return (journal is null ? null : new McpRecovery(root, journal), null);
        }
        catch (Exception exception)
        {
            return (null, exception.Message);
        }
    }
}
