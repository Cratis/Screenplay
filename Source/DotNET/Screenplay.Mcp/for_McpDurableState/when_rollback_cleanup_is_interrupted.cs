// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_rollback_cleanup_is_interrupted : given.a_durable_workspace
{
    [Fact]
    void should_finish_rollback_on_retry_after_removing_the_stages()
    {
        var interruptCleanup = false;
        var identityStage = string.Empty;
        var journal = McpRecoveryJournal.Prepare(Root, Proposal, new(OriginalState, McpState.Serialize(Proposal.Workspace)), syncDirectory: _ =>
        {
            if (interruptCleanup && !File.Exists(identityStage))
            {
                throw new IOException("Interrupted before retiring the recovered marker.");
            }
        });
        Interrupt(journal, installState: false);
        identityStage = journal.StateStage;
        interruptCleanup = true;

        Record.Exception(() => new McpRecovery(Root, journal).Rollback()).ShouldBeOfExactType<IOException>();
        Connection = new(new McpTools(new McpRoot(RootPath)));
        Initialize();

        var result = Call("recover-workspace", new { operationId = journal.Record.OperationId }).GetProperty("result").GetProperty("structuredContent");
        result.GetProperty("status").GetString().ShouldEqual("RolledBack");
        Workspace().Revision.ShouldEqual(Original.Revision);
        Files.Read(McpRecoveryJournal.FileName).ShouldBeNull();
    }
}
