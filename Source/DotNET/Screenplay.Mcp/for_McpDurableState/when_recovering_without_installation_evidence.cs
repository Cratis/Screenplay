// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_recovering_without_installation_evidence : given.a_durable_workspace
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_keep_a_matching_destination_without_a_durable_staging_record(bool legacyInstall)
    {
        var journal = Prepare();
        var change = journal.Changes.Single();
        var after = change.Entry.After!;
        var destination = Root.PathFor(after.Path);
        if (legacyInstall)
        {
            McpManagedFiles.WritePrivate(change.Stage!, [.. after.Bytes]);
            McpManagedFiles.WritePrivate(journal.StateStage, journal.Record.AfterState);
            File.Move(Root.PathFor(change.Entry.Before!.Path), change.Backup!);
            File.Move(change.Stage!, destination);
        }
        else
        {
            File.WriteAllBytes(destination, [.. after.Bytes]);
        }

        Connection = new(new McpTools(new McpRoot(RootPath)));
        Initialize();
        var recovery = Call("workspace-state").GetProperty("result").GetProperty("structuredContent").GetProperty("recovery");
        var result = Call("recover-workspace", new { operationId = journal.Record.OperationId }).GetProperty("result");

        recovery.GetProperty("canRollback").GetBoolean().ShouldBeFalse();
        result.GetProperty("isError").GetBoolean().ShouldBeTrue();
        result.GetProperty("structuredContent").GetProperty("conflict").GetString()!.ShouldContain("RecoveryConflict");
        File.ReadAllBytes(destination).ShouldEqual(after.Bytes.ToArray());
    }
}
