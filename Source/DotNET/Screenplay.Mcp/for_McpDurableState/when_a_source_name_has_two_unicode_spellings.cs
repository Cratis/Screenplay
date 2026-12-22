// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_a_source_name_has_two_unicode_spellings : for_McpConnection.given.a_connection
{
    const string Composed = "caf\u00e9.play";
    const string Decomposed = "cafe\u0301.play";

    string _operationId = null!;
    bool _separateEntries;
    JsonElement _recovery;

    void Establish()
    {
        var composed = Path.Combine(RootPath, Composed);
        var decomposed = Path.Combine(RootPath, Decomposed);
        File.Move(Path.Combine(RootPath, "application.play"), decomposed);
        _separateEntries = !File.Exists(composed);
        if (_separateEntries) File.Move(decomposed, composed);

        var workspace = Workspace();
        var proposal = Rename(workspace);
        var journal = McpRecoveryJournal.Prepare(Root, proposal, new(null, McpState.Serialize(proposal.Workspace)));
        _operationId = journal.Record.OperationId;
        if (_separateEntries) File.WriteAllText(decomposed, Source);
        Initialize();
    }

    void Because()
    {
        var status = Call("workspace-state").GetProperty("result").GetProperty("structuredContent").GetProperty("recovery");
        status.GetProperty("canRollback").GetBoolean().ShouldEqual(!_separateEntries);
        _recovery = Call("recover-workspace", new { operationId = _operationId }).GetProperty("result").GetProperty("structuredContent");
    }

    [Fact]
    void should_recover_a_single_owned_name_but_refuse_a_normalization_collision()
    {
        _recovery.GetProperty("success").GetBoolean().ShouldEqual(!_separateEntries);
        if (_separateEntries) _recovery.GetProperty("conflict").GetString()!.ShouldContain("RecoveryConflict");
        File.ReadAllText(Path.Combine(RootPath, Composed)).ShouldEqual(Source);
        File.ReadAllText(Path.Combine(RootPath, Decomposed)).ShouldEqual(Source);
    }
}
