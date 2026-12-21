// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_recovering_beside_an_unrelated_play_file : given.a_durable_workspace
{
    const string Unrelated = "module Other\n";
    McpRecoveryJournal _journal = null!;
    JsonElement _status;
    JsonElement _result;

    void Establish()
    {
        _journal = Prepare();
        Interrupt(_journal, installState: true);
        Directory.CreateDirectory(Path.Combine(RootPath, "notes"));
        File.WriteAllText(Path.Combine(RootPath, "notes", "unrelated.play"), Unrelated);
    }

    void Because()
    {
        _status = JsonSerializer.SerializeToElement(new McpRecovery(Root, _journal).Status());
        _result = Result(new McpWorkspaces(Root).Recover(Arguments(new { operationId = _journal.Record.OperationId })));
    }

    [Fact] void should_allow_rollback() => _status.GetProperty("canRollback").GetBoolean().ShouldBeTrue();
    [Fact] void should_roll_back() => _result.GetProperty("status").GetString().ShouldEqual("RolledBack");
    [Fact] void should_succeed() => _result.GetProperty("success").GetBoolean().ShouldBeTrue();
    [Fact] void should_restore_original_exact_source() => File.ReadAllText(Path.Combine(RootPath, "application.play")).ShouldEqual(Source);
    [Fact] void should_remove_new_source() => File.Exists(Path.Combine(RootPath, "renamed.play")).ShouldBeFalse();
    [Fact] void should_keep_the_unrelated_file() => File.ReadAllText(Path.Combine(RootPath, "notes", "unrelated.play")).ShouldEqual(Unrelated);
    [Fact] void should_remove_the_marker() => Files.Read(McpRecoveryJournal.FileName).ShouldBeNull();
}
