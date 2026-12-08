// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_a_source_stage_write_is_interrupted : given.a_durable_workspace
{
    McpDiskResult _result = null!;

    void Because() => _result = new McpDisk(Root, writeStage: (path, bytes) =>
    {
        McpManagedFiles.WritePrivate(path, bytes[..1]);
        throw new IOException("Interrupted stage write.");
    }).Apply(Proposal, new(OriginalState, McpState.Serialize(Proposal.Workspace)));

    [Fact] void should_roll_back_instead_of_leaving_an_unreplayable_journal() => _result.Status.ShouldEqual("RolledBack");
    [Fact] void should_leave_the_original_source_usable() => Workspace().Revision.ShouldEqual(Original.Revision);
    [Fact] void should_retire_the_marker_after_restoring_the_original_state() => Files.Read(McpRecoveryJournal.FileName).ShouldBeNull();
}
