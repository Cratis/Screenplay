// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_placeholders_differ : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;
    Diagnostic Norwegian => _diagnostics.Single(diagnostic => diagnostic.Location.Path == "app.nb.strings");

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.nb.strings", "// Title\ntitle = \"{second} {alpha}\""),
        new("app.de.strings", "title = \"{surname} {given}\""),
        new("app.en.strings", "title = \"{last} {first}\"")]);

    [Fact]
    void should_use_english_even_when_another_locale_sorts_first() =>
        _diagnostics.Select(diagnostic => diagnostic.Location.Path).SequenceEqual(["app.de.strings", "app.nb.strings"]).ShouldBeTrue();

    [Fact]
    void should_report_an_error_on_the_translation_that_differs_from_english() =>
        (Norwegian.Code, Norwegian.Severity, Norwegian.Location)
        .ShouldEqual(("PLAY1188", DiagnosticSeverity.Error, new SourceLocation(2, 1, "app.nb.strings")));

    [Fact]
    void should_report_the_sorted_missing_and_extra_names() =>
        Norwegian.Arguments.ShouldEqual(DiagnosticArguments.Empty
            .With("key", DiagnosticArgument.Text("title"))
            .With("locale", DiagnosticArgument.Text("nb"))
            .With("reference", DiagnosticArgument.Text("en"))
            .With("missing", DiagnosticArgument.Text("first,last"))
            .With("extra", DiagnosticArgument.Text("alpha,second")));
}
