// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_FormatCommand;

public class when_formatting_a_source : Specification
{
    string _root;

    void Establish() => _root = SpecFixtureDirectory.Create("format");

    void Destroy() => SpecFixtureDirectory.Delete(_root);

    [Theory]
    [InlineData(false, false, "\r\n", true)]
    [InlineData(false, false, "\n", false)]
    [InlineData(false, true, "\n", true)]
    [InlineData(true, false, "\n", true)]
    [InlineData(true, true, "\n", true)]
    void should_only_write_a_changed_file_when_not_checking(bool check, bool alreadyFormatted, string newline, bool finalNewline)
    {
        var folder = Path.Combine(_root, "nested");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "record.play");
        var canonical = $"type Record{newline}  a      String{newline}  longer String{(finalNewline ? newline : string.Empty)}";
        var source = alreadyFormatted ? canonical : canonical.Replace("a      String", "a String", StringComparison.Ordinal);
        File.WriteAllText(path, source);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-1));
        var previousWrite = File.GetLastWriteTimeUtc(path);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ToolCommands.Run(check ? ["format", _root, "--check"] : ["format", path], output, error);

        exit.ShouldEqual(check && !alreadyFormatted ? 1 : 0);
        File.ReadAllText(path).ShouldEqual(check ? source : canonical);
        if (check || alreadyFormatted) File.GetLastWriteTimeUtc(path).ShouldEqual(previousWrite);
        if (alreadyFormatted) output.ToString().ShouldBeEmpty();
        else output.ToString().ShouldContain("record.play");
        error.ToString().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("type Original\n  field String\n", "type Different\n  field String\n", null)]
    [InlineData("type Original\n  field String\n", "type Original\n  field String\n", "type Original\n  field  String\n")]
    [InlineData("  ! not a declaration\n", null, null)]
    void should_refuse_and_leave_the_original_when_a_safety_check_fails(string source, string? firstPrint, string? secondPrint)
    {
        var path = Path.Combine(_root, "unsafe.play");
        File.WriteAllText(path, source);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var count = 0;

        var exit = FormatCommand.Run([path], output, error, _ => ++count == 1 ? firstPrint! : secondPrint!);

        exit.ShouldEqual(1);
        File.ReadAllText(path).ShouldEqual(source);
        output.ToString().ShouldBeEmpty();
        error.ToString().ShouldContain("unsafe.play");
    }
}
