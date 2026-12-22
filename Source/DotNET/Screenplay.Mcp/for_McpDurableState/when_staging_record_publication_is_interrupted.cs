// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_staging_record_publication_is_interrupted : given.a_durable_workspace
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_restart_with_either_complete_marker(bool afterReplacement)
    {
        var publishing = false;
        var journal = McpRecoveryJournal.Prepare(Root, Proposal, new(OriginalState, McpState.Serialize(Proposal.Workspace)), syncDirectory: _ =>
        {
            if (publishing && McpRecoveryJournal.Load(Root)!.Record.StagesReady == afterReplacement)
            {
                throw new IOException("Interrupted while publishing the staging record.");
            }
        });
        var change = journal.Changes.Single();
        McpManagedFiles.WritePrivate(change.Stage!, [.. change.Entry.After!.Bytes]);
        McpManagedFiles.WritePrivate(journal.StateStage, journal.Record.AfterState);
        publishing = true;

        Record.Exception(() => journal.SetStagesReady(true)).ShouldBeOfExactType<IOException>();
        Connection = new(new McpTools(new McpRoot(RootPath)));
        Initialize();

        var status = Call("workspace-state").GetProperty("result").GetProperty("structuredContent").GetProperty("recovery");
        status.GetProperty("operationId").GetString().ShouldEqual(journal.Record.OperationId);
        status.GetProperty("canRollback").GetBoolean().ShouldBeTrue();
        var result = Call("recover-workspace", new { operationId = journal.Record.OperationId }).GetProperty("result").GetProperty("structuredContent");
        result.GetProperty("status").GetString().ShouldEqual("RolledBack");
        Workspace().Revision.ShouldEqual(Original.Revision);
    }
}
