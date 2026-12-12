// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_a_value_has_invalid_syntax : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.en.strings", "title = \"Invoice {number}\""),
        new("app.nb.strings", "// {number} identifies the invoice\r\n  title = \"🏷 {number\"\r\n")]);

    [Fact]
    void should_report_only_a_value_error_at_the_offending_character() =>
        (_diagnostics.Single().Code, _diagnostics.Single().Severity, _diagnostics.Single().Location)
        .ShouldEqual(("PLAY1189", DiagnosticSeverity.Error, new SourceLocation(2, 15, "app.nb.strings")));

    [Fact]
    void should_report_the_key_locale_and_utf16_offset_with_a_reason() =>
        _diagnostics.Single().Arguments.ShouldEqual(DiagnosticArguments.Empty
            .With("key", DiagnosticArgument.Text("title"))
            .With("locale", DiagnosticArgument.Text("nb"))
            .With("offset", DiagnosticArgument.Index(3))
            .With("reason", _diagnostics.Single().Arguments["reason"]));

    [Fact] void should_describe_the_value_error() => _diagnostics.Single().Arguments["reason"].Value.GetString().ShouldNotBeEmpty();
}
