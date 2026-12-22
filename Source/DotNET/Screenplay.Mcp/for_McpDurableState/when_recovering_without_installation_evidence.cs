// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_recovering_without_installation_evidence : given.a_durable_workspace
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_roll_back_only_after_the_matching_destination_is_moved_aside(bool legacyInstall)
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
        var arguments = new { operationId = journal.Record.OperationId };
        var result = Call("recover-workspace", arguments).GetProperty("result");

        recovery.GetProperty("canRollback").GetBoolean().ShouldBeFalse();
        result.GetProperty("isError").GetBoolean().ShouldBeTrue();
        var refusal = result.GetProperty("structuredContent");
        refusal.GetProperty("conflict").GetString()!.ShouldContain(destination);
        Files.Read(McpRecoveryJournal.FileName).ShouldNotBeNull();
        File.ReadAllBytes(destination).ShouldEqual(after.Bytes.ToArray());

        var holdingDirectory = SpecFixtureDirectory.Create("mcp-recovery-external-file");
        try
        {
            var saved = Path.Combine(holdingDirectory, "renamed.play");
            File.Move(destination, saved);
            var retried = Call("recover-workspace", arguments).GetProperty("result").GetProperty("structuredContent");

            retried.GetProperty("status").GetString().ShouldEqual("RolledBack");
            Workspace().Revision.ShouldEqual(Original.Revision);
            File.ReadAllBytes(saved).ShouldEqual(after.Bytes.ToArray());
        }
        finally
        {
            SpecFixtureDirectory.Delete(holdingDirectory);
        }
    }
}
