// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_lines_are_malformed : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.en.strings", "title = \"{name}\"\nnext = \"{number}\""),
        new("app.nb.strings", "   title = unquoted\n not an entry\nnext = \"{other}\"")]);

    [Fact]
    void should_report_both_malformed_lines_and_still_compare_valid_entries() =>
        _diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity, diagnostic.Location)).SequenceEqual([
            ("PLAY1190", DiagnosticSeverity.Error, new(1, 1, "app.nb.strings")),
            ("PLAY1190", DiagnosticSeverity.Error, new(2, 1, "app.nb.strings")),
            ("PLAY1188", DiagnosticSeverity.Error, new(3, 1, "app.nb.strings"))]).ShouldBeTrue();

    [Fact]
    void should_report_the_key_where_the_line_starts_with_one() =>
        _diagnostics[0].Arguments.ShouldEqual(DiagnosticArguments.Empty
            .With("locale", DiagnosticArgument.Text("nb"))
            .With("key", DiagnosticArgument.Text("title"))
            .With("text", DiagnosticArgument.Text("title = unquoted")));

    [Fact]
    void should_omit_the_key_when_the_line_does_not_start_with_one() =>
        _diagnostics[1].Arguments.ShouldEqual(DiagnosticArguments.Empty
            .With("locale", DiagnosticArgument.Text("nb"))
            .With("text", DiagnosticArgument.Text("not an entry")));
}
