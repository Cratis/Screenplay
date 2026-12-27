// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpConnection.when_reading_portable_contracts;

[PerFactSpecificationLifecycle]
public class and_reporting_undescribed_behaviors : when_exporting_the_executable_model.given.an_export
{
    const string Attachment = """
              screen Register
                uses Submit
                  command RegisterProject
        behavior Submit
          parameter command
          on click
            execute command
        """;

    void Establish()
    {
        File.WriteAllText(Path.Combine(RootPath, "application.play"), $"{Source}\n{Attachment}");
        Initialize();
    }

    [Theory]
    [InlineData("ui-contract", false)]
    [InlineData("executable-model", true)]
    void should_report_the_attachment_alongside_the_first_byte_page(string view, bool screens)
    {
        var revision = Content("open-workspace", new { applicationName = "Projects" }).GetProperty("revision").GetString();
        var first = Content("read-workspace", new { expectedRevision = revision, view, screens, limit = 64 });
        first.GetProperty("undescribedBehaviorCount").GetInt32().ShouldEqual(1);
        var behavior = first.GetProperty("undescribedBehaviors").EnumerateArray().Single();
        behavior.GetProperty("ownerPath").GetString().ShouldEqual("Projects.Registration.RegisterProject.Register");
        behavior.GetProperty("behavior").GetString().ShouldEqual("Submit");
        behavior.GetProperty("commands").EnumerateArray().Single().GetString().ShouldEqual("RegisterProject");

        var offset = first.GetProperty("page").GetProperty("nextOffset").GetInt32();
        var expectedModelRevision = first.GetProperty("modelRevision").GetString();
        object continuation = screens
            ? new { expectedRevision = revision, view, screens, offset, limit = 64, expectedModelRevision, expectedAttachmentManifestRevision = first.GetProperty("attachmentManifestRevision").GetString() }
            : new { expectedRevision = revision, view, offset, limit = 64, expectedModelRevision };
        var next = Content("read-workspace", continuation);
        next.GetProperty("undescribedBehaviorCount").GetInt32().ShouldEqual(1);
        next.TryGetProperty("undescribedBehaviors", out _).ShouldBeFalse();
    }
}
