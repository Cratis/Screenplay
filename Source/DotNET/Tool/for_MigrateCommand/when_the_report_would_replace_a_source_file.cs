// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_MigrateCommand;

[PerFactSpecificationLifecycle]
public class when_the_report_would_replace_a_source_file : given.a_screenplay_5_model
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_refuse_the_report_and_leave_the_source_untouched(bool dryRun)
    {
        string[] arguments = dryRun
            ? ["migrate", Root, "--from", "5", "--dry-run", "--report", Document]
            : ["migrate", Root, "--from", "5", "--report", Document];
        ToolCommands.Run(arguments, Output, Error).ShouldEqual(1);
        File.ReadAllText(Document).ShouldEqual(Screenplay5);
    }

    [Fact]
    void should_name_the_written_report_in_a_dry_run()
    {
        var report = Path.Combine(Root, "report.json");
        ToolCommands.Run(["migrate", Root, "--from", "5", "--dry-run", "--report", report], Output, Error).ShouldEqual(0);
        File.Exists(report).ShouldBeTrue();
        Output.ToString().ShouldContain(report);
    }
}
