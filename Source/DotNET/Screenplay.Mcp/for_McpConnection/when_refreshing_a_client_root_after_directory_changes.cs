// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_refreshing_a_client_root_after_directory_changes : given.a_dynamic_connection
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_keep_the_proposal_only_when_the_offered_directory_is_unchanged(bool replaceDirectory)
    {
        Initialize(true, RootsAnswer(ModelPath));
        var opened = Call("open-workspace", new { includeContent = true }).GetProperty("result").GetProperty("structuredContent");
        var workspace = ScreenplayWorkspaceSerializer.Deserialize(Encoding.UTF8.GetBytes(opened.GetProperty("workspaceJson").GetString()!));
        var revision = opened.GetProperty("revision").GetString();
        var proposal = Call("propose", new
        {
            expectedRevision = revision,
            expectedCatalogRevision = opened.GetProperty("catalogRevision").GetString(),
            operation = "move-document",
            documentId = workspace.Documents[0].Id.ToString(),
            path = "renamed.play"
        }).GetProperty("result").GetProperty("structuredContent");
        var proposalId = proposal.GetProperty("proposalId").GetString();
        if (replaceDirectory)
        {
            // Keep the original directory alive so a new directory cannot reuse its file identity.
            Directory.Move(ModelPath, Path.Combine(EmptyPath, "previous"));
            Directory.CreateDirectory(ModelPath);
            File.Copy(Path.Combine(EmptyPath, "previous", "application.play"), Path.Combine(ModelPath, "application.play"));
        }

        Connection.Handle(
            /*lang=json,strict*/ """{"jsonrpc":"2.0","method":"notifications/roots/list_changed"}""",
            new StringReader(RootsAnswer(ModelPath)),
            new StringWriter());

        var result = Call("read-proposal", new { proposalId });
        Failed(result).ShouldEqual(replaceDirectory);
        if (replaceDirectory)
        {
            result.GetProperty("result").GetProperty("structuredContent").GetProperty("failureKind").GetString().ShouldEqual("UnknownProposal");
        }
    }
}
