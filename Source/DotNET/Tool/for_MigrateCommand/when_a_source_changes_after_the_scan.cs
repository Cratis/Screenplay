// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json;

namespace Cratis.Screenplay.Tool.for_MigrateCommand;

public class when_a_source_changes_after_the_scan : given.a_screenplay_5_model
{
    const string LaterSource = """
        module Sales
          feature Billing
            toolbar actions
              button refresh title "Refresh" runs refresh
        """;

    string _laterPath;
    string _reportPath;
    byte[] _savedBytes;
    int _exitCode;
    string[] _written;

    void Establish()
    {
        _laterPath = Path.Combine(Root, "later.play");
        _reportPath = Path.Combine(Root, "report.json");
        File.WriteAllText(_laterPath, LaterSource);
        // An editor can change just the encoding. The decoded text is not a sufficient precondition.
        _savedBytes = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(LaterSource)];
    }

    void Because()
    {
        _exitCode = MigrateCommand.Run([Root, "--from", "5", "--report", _reportPath], Output, Error, path =>
        {
            if (path == Document)
            {
                File.WriteAllBytes(_laterPath, _savedBytes);
            }
        });
        using var report = JsonDocument.Parse(File.ReadAllText(_reportPath));
        _written = [.. report.RootElement.GetProperty("files").EnumerateArray()
            .Where(file => file.GetProperty("written").GetBoolean()).Select(file => file.GetProperty("path").GetString()!)];
    }

    [Fact] void should_fail() => _exitCode.ShouldEqual(1);
    [Fact] void should_keep_the_editor_save() => File.ReadAllBytes(_laterPath).ShouldEqual(_savedBytes);
    [Fact] void should_name_the_conflicting_source() => Error.ToString().ShouldContain("later.play");
    [Fact] void should_report_only_the_file_already_written() => _written.ShouldEqual(["application.play"]);
}
