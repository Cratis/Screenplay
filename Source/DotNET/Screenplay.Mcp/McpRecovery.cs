// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpRecovery(McpRoot root, McpRecoveryJournal journal)
{
    internal const string InstallationEvidenceMissing = "InstallationEvidenceMissing";
    internal const string InstallationEvidenceGuidance =
        "Keep the marker and remaining backups. Compare the named file with its backup, if one exists. " +
        "If the file is yours, move it out of the model root before retrying. " +
        "For an older operation, moving the named file aside lets rollback continue if there are no other conflicts.";

    readonly McpManagedFiles _files = new(root);

    internal object Status()
    {
        try
        {
            Preflight();
            return new { pending = true, operationId = journal.Record.OperationId, canRollback = true, conflict = (string?)null };
        }
        catch (Exception exception)
        {
            return new { pending = true, operationId = journal.Record.OperationId, canRollback = false, conflict = exception.Message };
        }
    }

    internal void Rollback()
    {
        // No writes (including cleanup) until every path and artifact has passed the complete preflight.
        var existing = Preflight();
        foreach (var path in existing)
        {
            journal.VerifyMarker();
            var before = Document(journal.Before, path);
            var destination = root.PathFor(path);
            var actual = ReadDocument(path, destination, before);
            if (actual is not null && !McpManagedFiles.Equal(actual, before))
            {
                File.Delete(destination);
            }
        }

        DiscardIncompleteStages();
        for (var index = 0; index < journal.Before.Documents.Length; index++)
        {
            journal.VerifyMarker();
            var document = journal.Before.Documents[index];
            var destination = root.PathFor(document.Path, createParents: true);
            var before = document.Bytes.ToArray();
            var current = ReadDocument(document.Path, destination, before);
            if (McpManagedFiles.Equal(current, before))
            {
                journal.Record.Access.Single(access => access.Path == document.Path.Value).Restore(destination);
                continue;
            }

            if (current is not null)
            {
                throw new McpFailure($"RecoveryConflict: '{document.Path}' changed during rollback.");
            }

            var temporary = journal.RestoreStage(index);
            StageOriginal(temporary, before);
            journal.Record.Access.Single(access => access.Path == document.Path.Value).Restore(temporary);
            File.Move(temporary, root.PathFor(document.Path));
        }

        RestoreState();
        RestoreNotes();
        RestoreReleaseBaseline();
        journal.VerifyRestoredDocuments();
        _files.Verify(McpState.FileName, journal.Record.BeforeState);
        journal.VerifyOriginalAccess();
        CleanupRestoreStages();
        journal.Complete(applied: false);
    }

    static byte[]? Document(ScreenplayWorkspace workspace, PortablePlayPath path) => workspace.Documents.SingleOrDefault(document => document.Path == path)?.Bytes.ToArray();

    static byte[]? ReadKnown(string path, byte[]? before, byte[]? after, int maximum = McpManagedFiles.MaximumStateBytes)
    {
        var actual = McpManagedFiles.ReadPath(path, maximum);
        if (actual is not null && !McpManagedFiles.Equal(actual, before) && !McpManagedFiles.Equal(actual, after))
        {
            throw new McpFailure($"RecoveryConflict: '{path}' contains unexpected external bytes; nothing may overwrite them.");
        }

        return actual;
    }

    static void CheckArtifact(string? path, byte[]? expected)
    {
        if (path is not null)
        {
            _ = ReadKnown(path, expected, expected);
        }
    }

    void DiscardIncompleteStages()
    {
        foreach (var scratch in journal.StageScratchFiles())
        {
            journal.VerifyMarker();
            McpManagedFiles.CheckExisting(scratch);
            if (File.Exists(scratch)) File.Delete(scratch);
        }
    }

    void StageOriginal(string path, byte[] bytes)
    {
        var existing = ReadKnown(path, bytes, bytes);
        if (existing is null)
        {
            McpManagedFiles.WriteStage(path, journal.Record.OperationId, bytes, McpManagedFiles.WritePrivate);
        }
    }

    PortablePlayPath[] Preflight()
    {
        journal.VerifyMarker();
        var paths = journal.OwnedDocumentPaths().ToArray();
        var existing = journal.ExistingOwnedDocumentPaths();
        if (!existing.IsSubsetOf(paths.Select(path => path.Value)))
        {
            throw new McpFailure("RecoveryConflict: an unexpected .play file exists; no files were restored or removed.");
        }

        VerifySources(paths, existing);

        _ = ReadDestination((_files.PathFor(McpState.FileName), journal.StateStage), (journal.Record.BeforeState, journal.Record.AfterState));
        PreflightNotes();
        PreflightReleaseBaseline();
        foreach (var change in journal.Changes)
        {
            CheckArtifact(change.Stage, change.Entry.After?.Bytes.ToArray());
            CheckArtifact(change.Backup, change.Entry.Before?.Bytes.ToArray());
        }

        CheckArtifact(journal.StateStage, journal.Record.AfterState);
        CheckArtifact(journal.StateBackup, journal.Record.BeforeState);
        for (var index = 0; index < journal.Before.Documents.Length; index++)
        {
            CheckArtifact(journal.RestoreStage(index), [.. journal.Before.Documents[index].Bytes]);
        }

        CheckArtifact(journal.StateRestoreStage, journal.Record.BeforeState);
        foreach (var scratch in journal.StageScratchFiles())
        {
            McpManagedFiles.CheckExisting(scratch);
        }

        journal.VerifyMarker();
        return [.. paths.Where(path => existing.Contains(path.Value))];
    }

    void VerifySources(PortablePlayPath[] paths, HashSet<string> existing)
    {
        var affected = journal.Changes.SelectMany(change => new[] { change.Entry.Before?.Path, change.Entry.After?.Path }).OfType<PortablePlayPath>().ToHashSet();
        foreach (var path in paths)
        {
            var content = existing.Contains(path.Value) ? ReadDocument(path, root.PathFor(path), Document(journal.Before, path)) : null;
            if (content is null && !affected.Contains(path))
            {
                throw new McpFailure($"RecoveryConflict: unchanged source '{path}' disappeared outside this transaction.");
            }
        }
    }

    void RestoreState()
    {
        journal.VerifyMarker();
        var path = _files.PathFor(McpState.FileName);
        var actual = ReadDestination((path, journal.StateStage), (journal.Record.BeforeState, journal.Record.AfterState));
        if (McpManagedFiles.Equal(actual, journal.Record.BeforeState))
        {
            journal.Record.StateAccess?.Restore(path);
            return;
        }

        if (actual is not null)
        {
            File.Delete(path);
        }

        if (journal.Record.BeforeState is not null)
        {
            StageOriginal(journal.StateRestoreStage, journal.Record.BeforeState);
            journal.Record.StateAccess!.Restore(journal.StateRestoreStage);
            File.Move(journal.StateRestoreStage, _files.PathFor(McpState.FileName));
        }
    }

    void CleanupRestoreStages()
    {
        for (var index = 0; index < journal.Before.Documents.Length; index++)
        {
            McpRecoveryJournal.DeleteKnown(journal.RestoreStage(index), [.. journal.Before.Documents[index].Bytes]);
        }

        McpRecoveryJournal.DeleteKnown(journal.StateRestoreStage, journal.Record.BeforeState);
    }

    byte[]? ReadDocument(PortablePlayPath path, string destination, byte[]? before)
    {
        var change = journal.Changes.FirstOrDefault(change => change.Entry.After?.Path == path)
            ?? journal.Changes.FirstOrDefault(change => change.Entry.Before?.Path == path);
        return ReadDestination((destination, change?.Stage), (before, Document(journal.After, path)), McpRoot.MaximumFileBytes);
    }

    byte[]? ReadDestination((string Path, string? Stage) destination, (byte[]? Before, byte[]? After) images, int maximum = McpManagedFiles.MaximumStateBytes)
    {
        var actual = ReadKnown(destination.Path, images.Before, images.After, maximum);
        if (actual is null || McpManagedFiles.Equal(actual, images.Before)) return actual;

        if (!journal.StageWasConsumed(destination.Stage))
        {
            throw new McpFailure($"RecoveryConflict: '{destination.Path}' matches the after image but the journal cannot show it was installed.")
            {
                FailureKind = InstallationEvidenceMissing
            };
        }

        return actual;
    }
}
