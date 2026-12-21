// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_recovering_beside_an_unrelated_play_file : given.a_durable_workspace
{
    const string Unrelated = "module Other\n";
    string _operationId = null!;
    JsonElement _status;
    JsonElement _result;
    JsonElement _opened;

    void Establish()
    {
        var journal = Prepare();
        _operationId = journal.Record.OperationId;
        Interrupt(journal, installState: true);
        Directory.CreateDirectory(Path.Combine(RootPath, "notes"));
        File.WriteAllText(Path.Combine(RootPath, "notes", "unrelated.play"), Unrelated);
        Connection = new(new McpTools(new McpRoot(RootPath)));
        Initialize();
    }

    void Because()
    {
        _status = Call("workspace-state").GetProperty("result").GetProperty("structuredContent").GetProperty("recovery");
        _result = Call("recover-workspace", new { operationId = _operationId }).GetProperty("result").GetProperty("structuredContent");
        _opened = Call("open-workspace").GetProperty("result");
    }

    [Fact] void should_allow_rollback() => _status.GetProperty("canRollback").GetBoolean().ShouldBeTrue();
    [Fact] void should_roll_back() => _result.GetProperty("status").GetString().ShouldEqual("RolledBack");
    [Fact] void should_succeed() => _result.GetProperty("success").GetBoolean().ShouldBeTrue();
    [Fact] void should_restore_original_exact_source() => File.ReadAllText(Path.Combine(RootPath, "application.play")).ShouldEqual(Source);
    [Fact] void should_remove_new_source() => File.Exists(Path.Combine(RootPath, "renamed.play")).ShouldBeFalse();
    [Fact] void should_keep_the_unrelated_file() => File.ReadAllText(Path.Combine(RootPath, "notes", "unrelated.play")).ShouldEqual(Unrelated);
    [Fact] void should_remove_the_marker() => Files.Read(McpRecoveryJournal.FileName).ShouldBeNull();
    [Fact] void should_refuse_reopening() => _opened.GetProperty("isError").GetBoolean().ShouldBeTrue();
    [Fact] void should_report_the_unmapped_file_as_an_identity_mapping_conflict() => _opened.GetProperty("structuredContent").GetProperty("message").GetString()!.Split(':', 2)[0].ShouldEqual("IdentityMappingConflict");
}
