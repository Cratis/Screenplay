// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow;

public class when_reading_rename_occurrences : given.an_authoring_connection
{
    const string Source = """
        system Remote
          ability Ping safe
        module Orders
          feature Placing
            slice StateChange Write
              command Place
                produces Placed
              event Placed
              specification Placement
                when Place
                then Placed
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_page_the_same_spans_for_a_handle_and_a_position(bool useDocumentId)
    {
        var revision = OpenFixture();
        var target = HandleFor(revision, "CommandSyntax");
        var first = Result("read-occurrences", new { expectedRevision = revision, target, limit = 1 });
        var position = useDocumentId
            ? (object)new { expectedRevision = revision, documentId = target.GetProperty("documentId").GetString(), line = 10, column = 14, offset = 1, limit = 1 }
            : new { expectedRevision = revision, path = "application.play", line = 10, column = 14, offset = 1, limit = 1 };
        var second = Result("read-occurrences", position);

        first.GetProperty("target").GetProperty("name").GetString().ShouldEqual("Place");
        second.GetProperty("target").GetProperty("handle").GetRawText().ShouldEqual(target.GetRawText());
        second.GetProperty("workspace").GetProperty("revision").GetString().ShouldEqual(revision);
        first.GetProperty("rename").GetProperty("available").GetBoolean().ShouldBeTrue();
        first.GetProperty("page").GetProperty("nextOffset").GetInt32().ShouldEqual(1);
        first.GetProperty("page").GetProperty("items")[0].GetProperty("role").GetString().ShouldEqual("Declaration");
        var reference = second.GetProperty("page").GetProperty("items")[0];
        reference.GetProperty("role").GetString().ShouldEqual("Reference");
        reference.GetProperty("line").GetInt32().ShouldEqual(10);
        reference.GetProperty("column").GetInt32().ShouldEqual(14);
        reference.GetProperty("length").GetInt32().ShouldEqual(5);
        File.ReadAllText(Path.Combine(RootPath, "application.play")).ShouldEqual(Source);
        second.GetProperty("workspace").GetProperty("catalogRevision").GetString().ShouldEqual(first.GetProperty("workspace").GetProperty("catalogRevision").GetString());
        first.GetRawText().ShouldNotContain("screenplayRenameProbe");
        second.GetRawText().ShouldNotContain("screenplayRenameProbe");
    }

    [Fact]
    public void should_report_the_refusal_without_occurrences()
    {
        var revision = OpenFixture();
        var target = HandleFor(revision, "SystemSyntax");
        var payload = Result("read-occurrences", new { expectedRevision = revision, target });
        var rename = Call("propose-rename", new
        {
            expectedRevision = revision,
            expectedCatalogRevision = payload.GetProperty("workspace").GetProperty("catalogRevision").GetString(),
            target,
            expectedName = "Remote",
            newName = "External"
        }).GetProperty("result").GetProperty("structuredContent");

        payload.GetProperty("rename").GetProperty("available").GetBoolean().ShouldBeFalse();
        payload.GetProperty("rename").GetProperty("reason").GetString().ShouldEqual(rename.GetProperty("conflicts")[0].GetProperty("message").GetString());
        payload.GetProperty("page").GetProperty("items").GetArrayLength().ShouldEqual(0);
    }

    [Fact]
    public void should_require_the_current_saved_revision()
    {
        var revision = OpenFixture();
        File.AppendAllText(Path.Combine(RootPath, "application.play"), "\n// changed\n");
        Open();
        var response = Call("read-occurrences", new { expectedRevision = revision, path = "application.play", line = 6, column = 15 });
        var error = response.GetProperty("result");
        error.GetProperty("isError").GetBoolean().ShouldBeTrue();
        error.GetProperty("structuredContent").GetProperty("failureKind").GetString().ShouldEqual("StaleRevision");
    }

    System.Text.Json.JsonElement HandleFor(string revision, string kind) => Result("read-ast", new { expectedRevision = revision, kind })
        .GetProperty("page").GetProperty("items")[0].GetProperty("handle");

    string OpenFixture()
    {
        File.WriteAllText(Path.Combine(RootPath, "application.play"), Source);
        Initialize();
        return Open().GetProperty("revision").GetString()!;
    }
}
