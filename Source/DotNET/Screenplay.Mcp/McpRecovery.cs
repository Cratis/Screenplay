// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpRecovery(McpRoot root, McpRecoveryJournal journal)
{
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
        Preflight();
        DiscardIncompleteStages();

        foreach (var path in Paths())
        {
            journal.VerifyMarker();
            var before = Document(journal.Before, path);
            var after = Document(journal.After, path);
            var destination = root.PathFor(PortablePlayPath.Parse(path));
            var alias = CaseOnlyAlias(path);
            var actual = ReadKnown(destination, before ?? alias?.Before, after ?? alias?.After);
            if (actual is not null && (alias is not null || !McpManagedFiles.Equal(actual, before)))
            {
                // Recreate the original name even when the bytes did not change.
                File.Delete(destination);
            }
        }

        for (var index = 0; index < journal.Before.Documents.Length; index++)
        {
            journal.VerifyMarker();
            var document = journal.Before.Documents[index];
            var destination = root.PathFor(document.Path, createParents: true);
            var before = document.Bytes.ToArray();
            var current = ReadKnown(destination, before, Document(journal.After, document.Path.Value));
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

    static byte[]? Document(ScreenplayWorkspace workspace, string path) => workspace.Documents.SingleOrDefault(document => document.Path.Value == path)?.Bytes.ToArray();

    static byte[]? ReadKnown(string path, byte[]? before, byte[]? after)
    {
        var actual = McpManagedFiles.ReadPath(path, McpManagedFiles.MaximumStateBytes);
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

    void Preflight()
    {
        journal.VerifyMarker();
        var paths = Paths().ToHashSet(StringComparer.Ordinal);

        // A .play file this operation does not own is neither read as a conflict nor touched; only an alias of an owned entry under another name is.
        var actual = root.Read(allowEmpty: true);
        if (actual.Any(document => !paths.Contains(document.Path.Value) && journal.Owns(document.Path.Value, paths)))
        {
            throw new McpFailure("RecoveryConflict: an unexpected .play file exists; no files were restored or removed.");
        }

        var affected = journal.Changes.SelectMany(change => new[] { change.Entry.Before?.Path.Value, change.Entry.After?.Path.Value }).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var alias = CaseOnlyAlias(path);
            var content = ReadKnown(root.PathFor(PortablePlayPath.Parse(path)), Document(journal.Before, path) ?? alias?.Before, Document(journal.After, path) ?? alias?.After);
            if (content is null && !affected.Contains(path))
            {
                throw new McpFailure($"RecoveryConflict: unchanged source '{path}' disappeared outside this transaction.");
            }
        }

        _ = ReadKnown(_files.PathFor(McpState.FileName), journal.Record.BeforeState, journal.Record.AfterState);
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
    }

    void RestoreState()
    {
        journal.VerifyMarker();
        var path = _files.PathFor(McpState.FileName);
        var actual = ReadKnown(path, journal.Record.BeforeState, journal.Record.AfterState);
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

    (byte[] Before, byte[] After)? CaseOnlyAlias(string path)
    {
        foreach (var before in journal.Before.Documents)
        {
            var after = journal.After.Documents.SingleOrDefault(document => document.Id == before.Id);
            if (after is not null && before.Path != after.Path &&
                before.Path.Value.Equals(after.Path.Value, StringComparison.OrdinalIgnoreCase) &&
                (path == before.Path.Value || path == after.Path.Value) &&
                McpDiskPaths.SameEntry(root, root.PathFor(before.Path), root.PathFor(after.Path)))
            {
                return (before.Bytes.ToArray(), after.Bytes.ToArray());
            }
        }

        return null;
    }

    IEnumerable<string> Paths() => journal.OwnedDocumentPaths();
}
