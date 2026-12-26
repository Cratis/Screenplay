// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_validating_actions_on_free_screens
{
    const string Application =
        """
        shape Entry
          name String
        behavior Pick
          on click
            when item.unseen == null
              notify info "Missing"
        <application>
        module Work
          <module>
          feature Items
            <feature>
            feature Open
              <nested>
              slice StateView List
                readmodel Row
                  itemId Uuid key
                  name String
                  tags String[]
                command Retry
                  itemId Uuid
                  name String
                query Rows => Row[]
                uses screen Shared
              slice StateView Again
                uses screen Shared
        """;

    const string CompetingApplication =
        """
        <application>
        module Work
          <module>
          feature Items
            <feature>
            slice StateView List
              readmodel Row
                itemId Uuid key
                declared String
              command Retry
                itemId Uuid
                declared String
              query Rows => Row[]
        module Other
          feature Adopters
            slice StateView Adopter
              readmodel Row
                itemId Uuid key
                adopting String
              command Retry
                itemId Uuid
                adopting String
              query Rows => Row[]
              uses screen <reference>
        """;

    static readonly string[] _guardedCodes =
    [
        DiagnosticCodes.UnknownActionSubjectField,
        DiagnosticCodes.UnresolvedActionSubject,
        DiagnosticCodes.UnreachableActionAlternative,
        DiagnosticCodes.UnknownActionArgumentProperty
    ];

    public static TheoryData<string, string, string, string> Problems()
    {
        (string Directives, string Code, string Text)[] problems =
        [
            ("action Retry for item\n  with name from item.missing", DiagnosticCodes.UnknownActionSubjectField, "item.missing"),
            ("action \"Again\"\n  when item.missing == null execute Retry", DiagnosticCodes.UnknownActionSubjectField, "item.missing"),
            ("action \"Again\"\n  when item.name == null execute Retry\n  when item.name == null and item.itemId == null execute Retry", DiagnosticCodes.UnreachableActionAlternative, "and item.itemId"),
            ("action Retry for item\n  with missing from item.name", DiagnosticCodes.UnknownActionArgumentProperty, "with missing"),
            ("action Retry for item\n  with name from item.tags", DiagnosticCodes.UnknownActionArgumentProperty, "item.tags"),
            ("on click\n  when item.missing == null\n    notify info \"Missing\"", DiagnosticCodes.UnknownActionSubjectField, "item.missing"),
            ("uses Pick", DiagnosticCodes.UnknownActionSubjectField, "item.unseen")
        ];
        var data = new TheoryData<string, string, string, string>();
        foreach (var site in new[] { "application", "module", "feature", "nested" })
        {
            foreach (var (directives, code, text) in problems) data.Add(site, directives, code, text);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Problems))]
    public void should_report_each_problem_once_where_it_is_written(string site, string directives, string code, string text)
    {
        var source = Declare(Application, site, "data Row[] via query Rows\n" + directives);
        Findings(source).ShouldContainOnly(At(source, code, text));
    }

    [Theory]
    [InlineData("application")]
    [InlineData("module")]
    [InlineData("feature")]
    [InlineData("nested")]
    public void should_accept_declared_fields_and_arguments(string site) =>
        Findings(Declare(Application, site, "data Row[] via query Rows\naction Retry for item\n  with name from item.name\non click\n  when item.name == null\n    notify info \"Missing\"")).ShouldBeEmpty();

    [Theory]
    [InlineData("application")]
    [InlineData("module")]
    [InlineData("feature")]
    [InlineData("nested")]
    public void should_accept_any_field_read_from_a_data_need(string site) =>
        Findings(Declare(Application, site, "data Entry[]\naction Retry for item\n  with name from item.missing")).ShouldBeEmpty();

    [Theory]
    [InlineData("module", "Work.Shared")]
    [InlineData("feature", "Work.Items.Shared")]
    public void should_resolve_names_where_the_screen_is_declared(string site, string reference)
    {
        Findings(DeclareCompeting(site, reference, "declared")).ShouldBeEmpty();
        var source = DeclareCompeting(site, reference, "adopting");
        Findings(source).ShouldContainOnly(
            At(source, DiagnosticCodes.UnknownActionArgumentProperty, "item.adopting"),
            At(source, DiagnosticCodes.UnknownActionSubjectField, "item.adopting"));
    }

    [Fact]
    public void should_stay_silent_when_the_names_are_ambiguous_in_the_application() =>
        Findings(DeclareCompeting("application", "Shared", "missing")).ShouldBeEmpty();

    static string DeclareCompeting(string site, string reference, string field) =>
        Declare(CompetingApplication, site, $"data Row[] via query Rows\naction Retry for item\n  with {field} from item.{field}").Replace("<reference>", reference, StringComparison.Ordinal);

    // Replaces the placeholder of the declaration site with the screen, and drops the other placeholders.
    static string Declare(string application, string site, string directives) =>
        string.Join('\n', application.Split('\n').SelectMany(line => line.Trim() switch
        {
            var text when text == $"<{site}>" => $"screen Shared\n  {directives.Replace("\n", "\n  ", StringComparison.Ordinal)}".Split('\n').Select(part => line[..line.IndexOf('<', StringComparison.Ordinal)] + part),
            "<application>" or "<module>" or "<feature>" or "<nested>" => [],
            _ => [line]
        }));

    static (string Code, int Line, int Column)[] Findings(string source) =>
        [.. new ScreenplayCompiler().Compile(source).Diagnostics
            .Where(diagnostic => _guardedCodes.Contains(diagnostic.Code))
            .Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line, diagnostic.Location.Column))];

    static (string Code, int Line, int Column) At(string source, string code, string text)
    {
        var lines = source.Split('\n');
        var index = Array.FindIndex(lines, line => line.Contains(text, StringComparison.Ordinal));
        return (code, index + 1, lines[index].Length - lines[index].TrimStart().Length + 1);
    }
}
