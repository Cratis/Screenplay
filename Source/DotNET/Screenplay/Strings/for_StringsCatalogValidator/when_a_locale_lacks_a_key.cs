// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_a_locale_lacks_a_key : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;
    Diagnostic MissingTitle => _diagnostics.Single(diagnostic => diagnostic.Location.Path == "copy/app.nb.strings");

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("copy/app.nb.strings", "extra = \"Ekstra\""),
        new("copy/app.en.strings", "title = \"Title\""),
        new("copy\\app.de.strings", "title = \"Titel\"\nextra = \"Extra\"")]);

    [Fact]
    void should_report_a_warning_for_each_gap_in_the_union_of_keys() =>
        _diagnostics.Select(diagnostic => (diagnostic.Code, diagnostic.Severity, diagnostic.Location)).SequenceEqual([
            ("PLAY1187", DiagnosticSeverity.Warning, new(1, 1, "copy/app.en.strings")),
            ("PLAY1187", DiagnosticSeverity.Warning, new(1, 1, "copy/app.nb.strings"))]).ShouldBeTrue();

    [Fact]
    void should_identify_the_missing_key_and_the_first_locale_that_defines_it() =>
        MissingTitle.Arguments.ShouldEqual(DiagnosticArguments.Empty
            .With("key", DiagnosticArgument.Text("title"))
            .With("locale", DiagnosticArgument.Text("nb"))
            .With("definedIn", DiagnosticArgument.Text("de")));
}
