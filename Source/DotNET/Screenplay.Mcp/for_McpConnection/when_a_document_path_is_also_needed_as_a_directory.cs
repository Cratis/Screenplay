// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_a_document_path_is_also_needed_as_a_directory : given.a_connection
{
    [Theory]
    [InlineData("group.play/detail.play")]
    [InlineData("GROUP.play/nested/detail.play")]
    void should_refuse_the_proposal_as_a_portable_path_collision(string path)
    {
        Initialize();
        var opened = Call("open-workspace", new { applicationName = "Projects" }).GetProperty("result").GetProperty("structuredContent");
        var result = Call("propose", new
        {
            expectedRevision = opened.GetProperty("revision").GetString(),
            expectedCatalogRevision = opened.GetProperty("catalogRevision").GetString(),
            operations = new[]
            {
                Add("group.play", "concept GroupLabel : String"),
                Add(path, "concept Detail : String")
            }
        }).GetProperty("result").GetProperty("structuredContent");

        ShouldReportPathCollision(result);
    }

    [Fact]
    void should_also_refuse_when_moving_the_file_that_would_become_a_directory()
    {
        Initialize();
        var opened = Call("open-workspace", new { applicationName = "Projects", includeContent = true }).GetProperty("result").GetProperty("structuredContent");
        var workspace = ScreenplayWorkspaceSerializer.Deserialize(Encoding.UTF8.GetBytes(opened.GetProperty("workspaceJson").GetString()!));
        var result = Call("propose", new
        {
            expectedRevision = opened.GetProperty("revision").GetString(),
            expectedCatalogRevision = opened.GetProperty("catalogRevision").GetString(),
            operation = "move-document",
            documentId = workspace.Documents[0].Id.ToString(),
            path = "application.play/moved.play"
        }).GetProperty("result").GetProperty("structuredContent");

        ShouldReportPathCollision(result);
    }

    static void ShouldReportPathCollision(JsonElement result)
    {
        result.GetProperty("success").GetBoolean().ShouldBeFalse();
        result.GetProperty("conflicts")[0].GetProperty("kind").GetString().ShouldEqual("PortablePathCollision");
    }

    static object Add(string path, string source) => new
    {
        operation = "add-document",
        path,
        bytesBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(source))
    };
}
