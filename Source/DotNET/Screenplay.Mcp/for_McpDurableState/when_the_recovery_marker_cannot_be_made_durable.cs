// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_the_recovery_marker_cannot_be_made_durable : given.a_durable_workspace
{
    Exception? _failure;
    bool _flushFailedWithMarkerVisible;
    bool _startedStaging;
    bool _startedMovingFiles;

    void Because() => _failure = Record.Exception(() => new McpDisk(Root,
        move: (source, destination) =>
        {
            _startedMovingFiles = true;
            File.Move(source, destination);
        },
        writeStage: (path, bytes) =>
        {
            _startedStaging = true;
            McpManagedFiles.WritePrivate(path, bytes);
        },
        syncDirectory: directory =>
        {
            var marker = Files.PathFor(McpRecoveryJournal.FileName);
            if (Path.GetDirectoryName(marker) == directory && File.Exists(marker))
            {
                _flushFailedWithMarkerVisible = true;
                throw new IOException("The directory could not be flushed.");
            }
        }).Apply(Proposal, new(OriginalState, McpState.Serialize(Proposal.Workspace))));

    [Fact] void should_try_to_flush_the_published_marker_directory() => _flushFailedWithMarkerVisible.ShouldBeTrue();
    [Fact] void should_refuse_the_apply() => _failure.ShouldBeOfExactType<McpFailure>();
    [Fact] void should_not_write_workspace_stages() => _startedStaging.ShouldBeFalse();
    [Fact] void should_not_begin_installation() => _startedMovingFiles.ShouldBeFalse();
    [Fact] void should_preserve_the_original_workspace() => Workspace().Revision.ShouldEqual(Original.Revision);
}
