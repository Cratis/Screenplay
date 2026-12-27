// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Ui.for_UndescribedBehaviors;

public class when_exporting_inline_behaviors_and_named_attachments
{
    const string Source = """
        behavior Attached
          parameter command
          parameter screen
          on click
            execute command
            navigate to screen
        module Projects
          feature Planning
            slice StateView List
              screen Projects
              screen Destination
        """;

    [Theory]
    [InlineData("layout", "Shell", "layout Shell\n  category Shell\n  content", 2)]
    [InlineData("module", "Projects", "module Projects", 2)]
    [InlineData("feature", "Projects.Planning", "  feature Planning", 4)]
    [InlineData("form", "Projects.Editor", "  form Editor for Inline", 4)]
    [InlineData("screen template", "Projects.Page", "  screen template Page\n    category Page\n    body", 4)]
    [InlineData("dialog template", "Projects.Editor", "  dialog template Editor\n    category Dialog\n    body", 4)]
    [InlineData("template content", "Projects.Page.body", "  screen template Page\n    category Page\n    body\n    content body", 6)]
    void should_report_inline_behaviors_and_named_attachments_when_the_contract_omits_both(string kind, string path, string owner, int indent)
    {
        var header = indent == 2 ? "module Projects" : "  feature Planning";
        var source = InsertAtOwner(header, owner, Attachments(indent));
        var parsed = new ScreenplayCompiler().Parse(source);
        Assert.True(parsed.Success);
        var syntax = parsed.Value!;

        var entries = UndescribedBehaviors.For(syntax);
        Assert.Collection(entries,
            entry => AssertEntry(entry, kind, path, null, "Inline"),
            entry => AssertEntry(entry, kind, path, "Attached", "Omitted"));
        var screen = UiContractBuilder.For(syntax, null, "Projects").Screens.Single(candidate => candidate.Name == "Projects");
        Assert.Empty(screen.Actions);
        Assert.Empty(screen.Navigation);
    }

    [Theory]
    [InlineData("screen", "", "", 8)]
    [InlineData("slot", ".body", "        template Page\n          body", 12)]
    [InlineData("section", ".main", "        section main", 10)]
    [InlineData("table", ".Rows", "        table Rows", 10)]
    [InlineData("component", ".grid", "        component Cratis.Blueprint.Default.dataList grid", 10)]
    [InlineData("component", ".grid.body.nested", "        component Cratis.Blueprint.Default.dataList grid\n          slot body\n            component Cratis.Blueprint.Default.dataList nested", 14)]
    [InlineData("screen contribution", ".Tools", "        contribute to Tools", 10)]
    void should_keep_inline_behaviors_in_the_contract_and_report_only_the_named_attachment(string kind, string path, string owner, int indent)
    {
        const string header = "      screen Projects";
        var source = InsertAtOwner(header, owner.Length == 0 ? header : $"{header}\n{owner}", Attachments(indent));
        var parsed = new ScreenplayCompiler().Parse(source);
        Assert.True(parsed.Success);
        var syntax = parsed.Value!;

        AssertEntry(Assert.Single(UndescribedBehaviors.For(syntax)), kind, $"Projects.Planning.List.Projects{path}", "Attached", "Omitted");
        var screen = UiContractBuilder.For(syntax, null, "Projects").Screens.Single(candidate => candidate.Name == "Projects");
        Assert.Equal("Inline", Assert.Single(screen.Actions).Command);
        Assert.Equal("Destination", Assert.Single(screen.Navigation).Screen);
    }

    static string InsertAtOwner(string header, string owner, string attachments) => Source.Replace(
        header, $"{owner}\n{attachments}{(owner.StartsWith(header, StringComparison.Ordinal) ? string.Empty : $"\n{header}")}", StringComparison.Ordinal);

    static string Attachments(int indent) => string.Join('\n', new[]
    {
        "on click", "  execute Inline", "  navigate to Destination", "uses Attached", "  command Omitted", "  screen Destination"
    }.Select(line => new string(' ', indent) + line));

    static void AssertEntry(UndescribedBehavior entry, string kind, string path, string? name, string command)
    {
        Assert.Equal((kind, path, name, "click"), (entry.OwnerKind, entry.OwnerPath, entry.Behavior, entry.Trigger));
        Assert.Equal(command, Assert.Single(entry.Commands));
        Assert.Equal("Destination", Assert.Single(entry.Screens));
    }
}
