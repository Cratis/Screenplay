// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpDurableState;

public class when_inspecting_a_retained_plan_during_recovery : given.a_durable_workspace
{
    string _operationId = null!;
    string _proposalId = null!;
    JsonElement _change;
    McpWorkspaces _session = null!;

    void Establish()
    {
        _session = new(Root);
        _ = _session.Open(McpJson.Empty);
        var proposal = Result(_session.Propose(Arguments(new
        {
            expectedRevision = Original.Revision.ToString(),
            expectedCatalogRevision = Original.IdentityCatalog.Revision.ToString(),
            operation = "move-document",
            documentId = Original.Documents.Single().Id.ToString(),
            path = "renamed.play",
            pinRepairEvidence = true
        }), expand: false));
        _proposalId = proposal.GetProperty("proposalId").GetString()!;
        _change = proposal.GetProperty("stateChange");
        _operationId = Prepare().Record.OperationId;
        using var oversized = File.Create(Path.Combine(RootPath, "oversized.play"));
        oversized.SetLength(McpRoot.MaximumFileBytes + 1L);
    }

    [Fact]
    void should_report_the_operation_and_the_retained_state_change()
    {
        var status = Result(_session.State(Arguments(new { proposalId = _proposalId })));
        VerifyRecovery(status);
        status.GetProperty("stateChange").GetProperty("afterRevision").GetString().ShouldEqual(_change.GetProperty("afterRevision").GetString());
    }

    [Theory]
    [InlineData("before")]
    [InlineData("after")]
    void should_page_the_retained_state_bytes(string view)
    {
        var expectedStateRevision = _change.GetProperty($"{view}Revision").GetString();
        var state = Result(_session.State(Arguments(new { proposalId = _proposalId, view, expectedStateRevision })));
        var bytes = view == "before" ? OriginalState : McpState.Serialize(Proposal.Workspace);
        state.GetProperty("content").GetProperty("bytesBase64").GetBytesFromBase64().ShouldEqual(bytes);
    }

    [Theory]
    [InlineData("status")]
    [InlineData("after")]
    void should_report_recovery_when_the_plan_is_no_longer_retained(string view)
    {
        var restarted = new McpWorkspaces(Root);
        var status = Result(restarted.State(Arguments(new { proposalId = _proposalId, view })));
        VerifyRecovery(status);
        status.GetProperty("stateChange").ValueKind.ShouldEqual(JsonValueKind.Null);
        status.GetProperty("stateChangeReason").GetString().ShouldNotBeNull();
    }

    void VerifyRecovery(JsonElement status)
    {
        var recovery = status.GetProperty("recovery");
        recovery.GetProperty("operationId").GetString().ShouldEqual(_operationId);
        recovery.GetProperty("canRollback").GetBoolean().ShouldBeTrue();
    }
}
