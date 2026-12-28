// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_validating_interactions_over_data_needs
{
    const string Application =
        """
        shape Entry
          name String
        behavior Pick
          on click
            when item.unlisted == null
              notify info "Missing"
        <application>
        module Work
          <module>
          feature Items
            <feature>
            slice StateView List
              readmodel Row
                name String
              command Retry
                name String
              query Rows => Row[]
              <slice>
        """;

    static readonly string[] _sites = ["application", "module", "feature", "slice"];

    static readonly string[] _guardedCodes =
    [
        DiagnosticCodes.UnknownActionSubjectField,
        DiagnosticCodes.UnresolvedActionSubject,
        DiagnosticCodes.UnreachableActionAlternative,
        DiagnosticCodes.UnknownActionArgumentProperty
    ];

    public static TheoryData<string, string> ResolvedNeeds()
    {
        string[] screens =
        [
            "data Entry[]\non click\n  when item.unlisted == null\n    execute Retry\n      with name from item.unlisted",
            "data Entry[]\nuses Pick",
            "data Entry[]\ntable Entry\n  column name\n  on click\n    when item.unlisted == null\n      execute Retry\n        with name from item.unlisted",
            "data Entry[]\ntable Entry\n  column name\n  uses Pick",
            "data Entry[] as open\ntable open\n  column name\n  on click\n    when item.unlisted == null\n      execute Retry\n        with name from item.unlisted",
            "data Entry[] as open\ndata Entry[] as overdue\ntable open\n  column name\n  on click\n    when item.unlisted == null\n      execute Retry\n        with name from item.unlisted",
            "data Entry\ntable lines\n  column name\n  on click\n    when item.unlisted == null\n      execute Retry\n        with name from item.unlisted",
            "data Entry[]\ncomponent App.Panel panel\n  on click\n    when item.unlisted == null\n      execute Retry\n        with name from item.unlisted",
            "data Row[] via query Rows\nsection nested\n  data Entry[]\n  on click\n    when item.unlisted == null\n      execute Retry\n        with name from item.unlisted"
        ];
        var data = new TheoryData<string, string>();
        foreach (var site in _sites)
        {
            foreach (var directives in screens) data.Add(site, directives);
        }

        return data;
    }

    public static TheoryData<string, string, string, string> Problems()
    {
        (string Directives, string Code, string Text)[] problems =
        [
            ("data Entry[] as open\ndata Entry[] as overdue\non click\n  when item.unlisted == null\n    execute Retry\n      with name from item.unlisted", DiagnosticCodes.UnresolvedActionSubject, "on click"),
            ("data Entry[]\ndata Row[] via query Rows\non click\n  when item.unlisted == null\n    execute Retry\n      with name from item.unlisted", DiagnosticCodes.UnresolvedActionSubject, "on click"),
            ("data Entry[] as open\ndata Entry[] as overdue\nuses Pick", DiagnosticCodes.UnresolvedActionSubject, "uses Pick"),
            ("data Entry[]\non click\n  when item.name == null\n    execute Retry\n      with absent from item.name", DiagnosticCodes.UnknownActionArgumentProperty, "with absent"),
            ("data Entry[]\non click\n  when item.name == null\n    notify info \"First\"\n  when item.name == null and item.other == null\n    notify info \"Second\"", DiagnosticCodes.UnreachableActionAlternative, "and item.other")
        ];
        var data = new TheoryData<string, string, string, string>();
        foreach (var site in _sites)
        {
            foreach (var (directives, code, text) in problems) data.Add(site, directives, code, text);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ResolvedNeeds))]
    public void should_resolve_the_need_without_checking_its_fields(string site, string directives) =>
        Findings(Declare(site, directives)).ShouldBeEmpty();

    [Theory]
    [MemberData(nameof(Problems))]
    public void should_report_each_problem_once(string site, string directives, string code, string text)
    {
        var source = Declare(site, directives);
        var lines = source.Split('\n');
        var screen = Array.FindIndex(lines, line => line.Trim() == "screen Shared");
        Findings(source).ShouldContainOnly((code, Array.FindIndex(lines, screen, line => line.Contains(text, StringComparison.Ordinal)) + 1));
    }

    // Replaces the placeholder of the declaration site with the screen, and drops the other placeholders.
    static string Declare(string site, string directives) =>
        string.Join('\n', Application.Split('\n').SelectMany(line => line.Trim() switch
        {
            var text when text == $"<{site}>" => $"screen Shared\n  {directives.Replace("\n", "\n  ", StringComparison.Ordinal)}".Split('\n').Select(part => line[..line.IndexOf('<', StringComparison.Ordinal)] + part),
            "<application>" or "<module>" or "<feature>" or "<slice>" => [],
            _ => [line]
        }));

    static (string Code, int Line)[] Findings(string source) =>
        [.. new ScreenplayCompiler().Compile(source).Diagnostics
            .Where(diagnostic => _guardedCodes.Contains(diagnostic.Code))
            .Select(diagnostic => (diagnostic.Code, diagnostic.Location.Line))];
}
