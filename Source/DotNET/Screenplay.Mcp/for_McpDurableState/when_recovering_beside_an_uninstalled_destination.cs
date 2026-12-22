// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_recovering_beside_an_uninstalled_destination : given.a_durable_workspace
{
    string _operationId = null!;
    byte[] _externalBytes = [];
    JsonElement _status;
    JsonElement _result;

    void Establish()
    {
        var journal = Prepare();
        _operationId = journal.Record.OperationId;
        var change = journal.Changes.Single();
        _externalBytes = [.. change.Entry.After!.Bytes];
        McpManagedFiles.WritePrivate(change.Stage!, _externalBytes);
        McpManagedFiles.WritePrivate(journal.StateStage, journal.Record.AfterState);
        journal.SetStagesReady(true);
        File.Move(Root.PathFor(change.Entry.Before!.Path), change.Backup!);
        File.WriteAllBytes(Root.PathFor(change.Entry.After!.Path), _externalBytes);
        Connection = new(new McpTools(new McpRoot(RootPath)));
        Initialize();
    }

    void Because()
    {
        _status = Call("workspace-state").GetProperty("result").GetProperty("structuredContent").GetProperty("recovery");
        _result = Call("recover-workspace", new { operationId = _operationId }).GetProperty("result");
    }

    [Fact] void should_not_allow_rollback() => _status.GetProperty("canRollback").GetBoolean().ShouldBeFalse();
    [Fact] void should_refuse_recovery() => _result.GetProperty("isError").GetBoolean().ShouldBeTrue();
    [Fact] void should_report_a_recovery_conflict() => _result.GetProperty("structuredContent").GetProperty("conflict").GetString()!.ShouldContain("RecoveryConflict");
    [Fact] void should_keep_the_externally_written_file() => File.ReadAllBytes(Path.Combine(RootPath, "renamed.play")).ShouldEqual(_externalBytes);
}
