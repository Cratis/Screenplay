// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Tool.for_MigrateCommand;

public class when_the_application_of_a_selected_file_has_errors : given.a_screenplay_5_model
{
    const string OtherSource = "import \"missing.play\"";
    string _otherFile;
    int _exitCode;
    JsonElement _report;

    void Establish()
    {
        _otherFile = Path.Combine(Root, "other.play");
        File.WriteAllText(_otherFile, OtherSource);
    }

    void Because()
    {
        var reportPath = Path.Combine(Root, "report.json");
        _exitCode = MigrateCommand.Run([Document, "--from", "5", "--report", reportPath], Output, Error);
        using var report = JsonDocument.Parse(File.ReadAllText(reportPath));
        _report = report.RootElement.Clone();
    }

    [Fact] void should_need_review() => _exitCode.ShouldEqual(2);
    [Fact] void should_leave_the_unselected_file_alone() => File.ReadAllText(_otherFile).ShouldEqual(OtherSource);
    [Fact] void should_report_only_the_selected_file_as_a_migration() => _report.GetProperty("files").EnumerateArray().Single().GetProperty("written").GetBoolean().ShouldBeTrue();
    [Fact] void should_print_the_diagnostic_source() => Output.ToString().ShouldContain("other.play");

    [Fact]
    void should_preserve_the_other_files_diagnostic_in_the_report()
    {
        _report.TryGetProperty("diagnostics", out var diagnostics).ShouldBeTrue();
        var diagnostic = diagnostics.EnumerateArray().Single(item => item.GetProperty("code").GetString() == DiagnosticCodes.ImportedFileNotFound);
        diagnostic.GetProperty("path").GetString().ShouldEqual("other.play");
        diagnostic.GetProperty("line").GetInt32().ShouldEqual(1);
    }
}
