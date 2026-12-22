// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpDisk(McpRoot root, Action<string, string>? move = null, Action<string, byte[]>? writeStage = null, Action<string>? syncDirectory = null)
{
    readonly Action<string, string> _move = move ?? ((source, destination) => File.Move(source, destination));

    readonly Action<string, byte[]> _writeStage = writeStage ?? McpManagedFiles.WritePrivate;

    internal McpDiskResult Apply(IMcpProposal proposal, McpStatePlan? state = null, Action? verifyEvidence = null, string? operationId = null)
    {
        if (!proposal.Accepted || proposal.WritePlan.BeforeRevision != proposal.Before.Revision ||
            proposal.WritePlan.BeforeCatalogRevision != proposal.Before.IdentityCatalog.Revision ||
            proposal.WritePlan.AfterRevision != proposal.Workspace.Revision ||
            proposal.WritePlan.AfterCatalogRevision != proposal.Workspace.IdentityCatalog.Revision)
        {
            throw new McpFailure("InvalidProposal: the server proposal is not a successful revision-bound transaction.");
        }

        McpRecoveryJournal.RefusePending(root);
        var files = new McpManagedFiles(root);
        state ??= new(files.Read(McpState.FileName), McpState.Serialize(proposal.Workspace));
        files.Verify(McpState.FileName, state.Before);
        root.Verify(proposal.Before);
        var pathConflict = WorkspaceTransactionOperations.PortableFileDirectoryCollision(proposal.Workspace.Documents.Concat(proposal.Before.Documents));
        if (pathConflict is not null)
        {
            throw new McpFailure($"DestinationOccupied: {pathConflict.Message}");
        }

        CheckDestinations(proposal);
        var journal = McpRecoveryJournal.Prepare(root, proposal, state, operationId, syncDirectory);
        var changes = journal.Changes;
        try
        {
            Stage(journal);
            WriteStage(journal, journal.StateStage, state.After);
            StageNotes(journal);
            StageReleaseBaseline(journal);
            journal.VerifyMarker();
            root.Verify(proposal.Before);
            files.Verify(McpState.FileName, state.Before);
            CheckDestinations(proposal);

            // Last pre-install check under the existing exclusive-writer assumption, not a kernel-atomic lock.
            verifyEvidence?.Invoke();
            journal.VerifyNotes(applied: false);
            journal.VerifyReleaseBaseline(applied: false);
            journal.SetStagesReady(true);
            Backup(changes, journal);
            Install(changes, journal);
            InstallIdentityState(files, state, journal);
            InstallNotes(files, journal);
            InstallReleaseBaseline(files, journal);
            root.Verify(proposal.Workspace);
            files.Verify(McpState.FileName, state.After);
            journal.Complete(applied: true);
        }
        catch (Exception exception)
        {
            var recovery = new List<string> { $"Apply failed: {exception.Message}" };
            var restored = false;
            try
            {
                new McpRecovery(root, journal).Rollback();
                restored = true;
            }
            catch (Exception failure)
            {
                recovery.Add($"RecoveryRequired: {failure.Message}. Preserve .screenplay/pending.json and all backup files; inspect workspace-state before explicit rollback.");
                recovery.AddRange(changes.Where(change => change.Backup is not null).Select(change => $"Recovery backup: '{change.Backup}'"));
                recovery.Add($"Identity backup: '{journal.StateBackup}'");
            }

            var failureKind = exception is McpFailure rejected ? rejected.FailureKind : "ApplyRolledBack";
            return new(false, restored ? "RolledBack" : "RecoveryRequired", recovery, changes.Length, changes.Count(change => change.Installed))
            {
                FailureKind = restored ? failureKind : "RecoveryRequired"
            };
        }

        return new(true, $"Applied {changes.Length} document changes and durable identity state", [], changes.Length, changes.Count(change => change.Installed));
    }

    static void VerifyBytes(string path, WorkspaceDocument document)
    {
        if (!McpManagedFiles.Equal(McpManagedFiles.ReadPath(path, McpRoot.MaximumBytes), [.. document.Bytes]))
        {
            throw new McpFailure($"DiskDrift: '{document.Path}' changed.");
        }
    }

    void CheckDestinations(IMcpProposal proposal)
    {
        var originals = proposal.Before.Documents.ToDictionary(document => document.Id);
        var before = proposal.Before.Documents.Select(document => document.Path.Value).ToHashSet(StringComparer.Ordinal);
        foreach (var document in proposal.Workspace.Documents)
        {
            var path = root.PathFor(document.Path);
            McpManagedFiles.CheckExisting(path);
            if (!before.Contains(document.Path.Value) && (File.Exists(path) || Directory.Exists(path)) &&
                !(originals.TryGetValue(document.Id, out var original) &&
                  original.Path != document.Path &&
                  original.Path.Value.Equals(document.Path.Value, StringComparison.OrdinalIgnoreCase) &&
                  McpDiskPaths.SameEntry(root, root.PathFor(original.Path), path)))
            {
                throw new McpFailure($"DestinationOccupied: '{document.Path}' is not owned by this workspace.");
            }
        }
    }

    void Stage(McpRecoveryJournal journal)
    {
        foreach (var change in journal.Changes.Where(change => change.Entry.After is not null))
        {
            _ = root.PathFor(change.Entry.After!.Path, createParents: true);
            WriteStage(journal, change.Stage!, [.. change.Entry.After.Bytes]);
        }
    }

    void WriteStage(McpRecoveryJournal journal, string path, byte[] bytes) =>
        McpManagedFiles.WriteStage(path, journal.Record.OperationId, bytes, _writeStage);

    void Backup(IEnumerable<McpDiskChange> changes, McpRecoveryJournal journal)
    {
        foreach (var change in changes.Where(change => change.Entry.Before is not null))
        {
            journal.VerifyMarker();
            var before = change.Entry.Before!;
            var path = root.PathFor(before.Path);
            VerifyBytes(path, before);
            McpManagedFiles.CheckExisting(change.Backup!);
            _move(path, change.Backup!);
        }
    }

    void Install(IEnumerable<McpDiskChange> changes, McpRecoveryJournal journal)
    {
        foreach (var change in changes.Where(change => change.Entry.After is not null))
        {
            journal.VerifyMarker();
            var path = root.PathFor(change.Entry.After!.Path);
            VerifyBytes(change.Stage!, change.Entry.After);
            if (change.Backup is not null)
            {
                VerifyBytes(change.Backup, change.Entry.Before!);
                McpFileAccess.Preserve(change.Backup, change.Stage!);
            }

            // Backup vacated the original name first; the stage is a separate entry even for a case-only rename.
            _move(change.Stage!, path);
            change.Installed = true;
        }
    }

    void InstallState(McpManagedFiles files, McpStatePlan state, McpRecoveryJournal journal)
    {
        journal.VerifyMarker();
        files.Verify(McpState.FileName, state.Before);
        if (state.Before is not null)
        {
            _move(files.PathFor(McpState.FileName), journal.StateBackup);
            McpFileAccess.Preserve(journal.StateBackup, journal.StateStage);
        }

        if (!McpManagedFiles.Equal(McpManagedFiles.ReadPath(journal.StateStage, McpManagedFiles.MaximumStateBytes), state.After))
        {
            throw new McpFailure("IdentityStateDrift: staged identities changed before installation.");
        }

        _move(journal.StateStage, files.PathFor(McpState.FileName));
    }
}
