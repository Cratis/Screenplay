// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpRecoveryJournal
{
    internal bool StageWasConsumed(string? stage) => Record.StagesReady && stage is not null && !IsPresent(stage);

    internal void SetStagesReady(bool ready)
    {
        VerifyMarker();
        var marker = _files.PathFor(FileName);

        // Persist the stage entries and their new parent directories before publishing installation evidence.
        // On rollback this instead persists restoration before invalidating that evidence and deleting unused stages.
        SyncChangedDirectories(marker);
        var record = Record with { StagesReady = ready };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(record);
        CheckSize(bytes);
        McpManagedFiles.WritePrivate(JournalUpdate, bytes);
        VerifyMarker();
        File.Move(JournalUpdate, marker, overwrite: true);
        Record = record;
        _bytes = bytes;
        VerifyMarker();
        _syncDirectory?.Invoke(Path.GetDirectoryName(marker)!);
    }

    static IEnumerable<string> DirectoryChain(string directory, string ancestor)
    {
        for (var current = directory; current is not null; current = Path.GetDirectoryName(current))
        {
            yield return current;
            if (current == ancestor) yield break;
        }
    }

    static bool IsPresent(string path)
    {
        try
        {
            _ = File.GetAttributes(path);
            return true;
        }
        catch (IOException failure) when (failure is DirectoryNotFoundException or FileNotFoundException)
        {
            return false;
        }
    }

    void PublishMarker()
    {
        var anchor = _root.DirectoryPath;
        while (_syncDirectory is not null && !IsPresent(anchor))
        {
            anchor = Path.GetDirectoryName(anchor)!;
        }

        var temporary = OperationPath(_root, Record.OperationId, "journal", create: true);
        var marker = _files.PathFor(FileName);

        // WritePrivate flushes the journal bytes to disk before publishing that same file as pending.json.
        McpManagedFiles.WritePrivate(temporary, _bytes);
        File.Move(temporary, marker);
        VerifyMarker();
        if (_syncDirectory is null) return;

        try
        {
            // Flush from the marker directory through any newly created workspace directories to their existing parent.
            foreach (var directory in DirectoryChain(Path.GetDirectoryName(marker)!, anchor))
            {
                _syncDirectory(directory);
            }
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or McpFailure)
        {
            // No workspace file has been modified; retain the visible marker rather than assuming its publication is durable.
            throw new McpFailure($"RecoveryRequired: could not persist .screenplay/pending.json before apply. {failure.Message}") { FailureKind = "RecoveryRequired" };
        }
    }

    static void CheckSize(byte[] bytes)
    {
        if (bytes.Length > McpManagedFiles.MaximumJournalBytes)
        {
            throw new McpFailure("Recovery journal exceeds the bounded 64 MiB operation envelope; choose a smaller workspace.");
        }
    }

    void SyncChangedDirectories(string marker)
    {
        if (_syncDirectory is null) return;

        var root = _root.DirectoryPath;

        // Source stages and backups share the parents of the live files; all metadata lives beside the marker.
        var directories = Changes.SelectMany(change => new[] { change.Stage, change.Backup }).OfType<string>()
            .Append(marker)
            .SelectMany(path => DirectoryChain(Path.GetDirectoryName(path)!, root))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(directory => directory.Length);
        foreach (var directory in directories.Where(IsPresent))
        {
            _syncDirectory(directory);
        }
    }
}
