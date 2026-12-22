// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Tool.for_FormatCommand;

public class when_formatting_a_source : Specification
{
    string _root;

    void Establish() => _root = SpecFixtureDirectory.Create("format");

    void Destroy() => SpecFixtureDirectory.Delete(_root);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_report_invalid_input_when_the_folder_has_no_play_files(bool check)
    {
        using var error = new StringWriter();

        var exit = ToolCommands.Run(check ? ["format", _root, "--check"] : ["format", _root], TextWriter.Null, error);

        exit.ShouldEqual(2);
        error.ToString().ShouldContain(Path.GetFileName(_root));
    }

    [Fact]
    void should_report_invalid_input_for_an_unknown_option() =>
        ToolCommands.Run(["format", "--unknown"], TextWriter.Null, TextWriter.Null).ShouldEqual(2);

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

    [Fact]
    void should_format_an_imported_fragment_without_changing_the_importing_file()
    {
        const string application = "module Shop\n    feature Orders\n        import \"slices/list.play\"\n";
        const string fragment = "slice StateView ListOrders\n    readmodel OrderRow\n        id Uuid\n    query ListOrders => OrderRow[]\n";
        const string formatted = "slice StateView ListOrders\n  readmodel OrderRow\n    id Uuid\n  query ListOrders => OrderRow[]\n";
        var folder = Directory.CreateDirectory(Path.Combine(_root, "slices"));
        var root = Path.Combine(_root, "application.play");
        var path = Path.Combine(folder.FullName, "list.play");
        File.WriteAllText(root, application);
        File.WriteAllText(path, fragment);
        using var output = new StringWriter();
        using var error = new StringWriter();

        ToolCommands.Run(["format", path], output, error).ShouldEqual(0);

        File.ReadAllText(path).ShouldEqual(formatted);
        File.ReadAllText(root).ShouldEqual(application);
    }

    [Fact]
    void should_keep_order_and_authored_groups_while_aligning_columns()
    {
        const string source = """
            concept Id : Uuid
            concept Longer : String


            concept Name : String
            type Record
                id Id
                longer Longer
                // A separate group
                a Name
                fullName Name

            policy IsAllowed
              ```csharp
              a = "value";
              longer  = "another value";
              return true;
              ```

            sticky note on personas
              description "Keep  two spaces"
              position 20 30
            """;
        const string expected = """
            concept Id     : Uuid
            concept Longer : String

            concept Name : String
            type Record
              id     Id
              longer Longer
              // A separate group
              a        Name
              fullName Name

            policy IsAllowed
              ```csharp
              a = "value";
              longer  = "another value";
              return true;
              ```

            sticky note on personas
              description "Keep  two spaces"
              position 20 30
            """;
        var path = Path.Combine(_root, "groups.play");
        File.WriteAllText(path, source.Replace("id Id", "id Id  ", StringComparison.Ordinal));
        using var output = new StringWriter();
        using var error = new StringWriter();

        ToolCommands.Run(["format", path], output, error).ShouldEqual(0);

        File.ReadAllText(path).ShouldEqual(expected);
    }

    [Fact]
    void should_align_validation_messages_without_changing_the_match_expression()
    {
        const string source = """
            concept Name : String
              validate
                not empty message "Required"
                matches "^a  message b$" message "Wrong format"
            """;
        var path = Path.Combine(_root, "validation.play");
        File.WriteAllText(path, source);
        using var output = new StringWriter();
        using var error = new StringWriter();

        ToolCommands.Run(["format", path], output, error).ShouldEqual(0);

        var lines = File.ReadAllLines(path);
        lines[3].ShouldEqual("    matches \"^a  message b$\" message \"Wrong format\"");
        lines[2].IndexOf("message \"Required\"", StringComparison.Ordinal)
            .ShouldEqual(lines[3].IndexOf("message \"Wrong format\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("type Original\n  field String\n", "type Different\n  field String\n", null)]
    [InlineData("type Original\n  // Keep the  gap\n  field String\n", "type Original\n  // Keep the gap\n  field String\n", null)]
    [InlineData("type A\n  field String\ntype B\n  other String\n", "type B\n  other String\ntype A\n  field String\n", null)]
    [InlineData("type A\n  field String\ntype B\n  other String\n", "type A\n  field String\n  type B\n    other String\n", null)]
    [InlineData("type Original\n  field String\n", "type Original\n  field String\n", "type Original\n  field  String\n")]
    [InlineData("  ! not a declaration\n", null, null)]
    void should_refuse_and_leave_the_original_when_a_safety_check_fails(string source, string? firstLayout, string? secondLayout)
    {
        var path = Path.Combine(_root, "unsafe.play");
        File.WriteAllText(path, source);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var count = 0;

        var exit = FormatCommand.Run([path], output, error, (_, _) => ++count == 1 ? firstLayout! : secondLayout!);

        exit.ShouldEqual(1);
        File.ReadAllText(path).ShouldEqual(source);
        output.ToString().ShouldBeEmpty();
        error.ToString().ShouldContain("unsafe.play");
    }

    [Fact]
    void should_refuse_a_named_file_the_folder_scan_does_not_find_under_that_name()
    {
        const string source = "type Record\n  a String\n  longer String\n";
        var path = Path.Combine(_root, "record.play");
        File.WriteAllText(path, source);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ToolCommands.Run(["format", Path.Combine(_root, "RECORD.play"), "--check"], output, error);

        exit.ShouldEqual(1);
        File.ReadAllText(path).ShouldEqual(source);
        error.ToString().ShouldContain("RECORD.play");
    }

    [Fact]
    void should_refuse_to_replace_a_symbolic_link()
    {
        if (OperatingSystem.IsWindows()) return;
        const string source = "type Record\n  a String\n  longer String\n";
        var target = Path.Combine(_root, "target.txt");
        File.WriteAllText(target, source);
        var link = Path.Combine(_root, "link.play");
        File.CreateSymbolicLink(link, target);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ToolCommands.Run(["format", link], output, error);

        exit.ShouldEqual(1);
        new FileInfo(link).LinkTarget.ShouldEqual(target);
        File.ReadAllText(target).ShouldEqual(source);
        error.ToString().ShouldContain("symbolic link");
    }
}
