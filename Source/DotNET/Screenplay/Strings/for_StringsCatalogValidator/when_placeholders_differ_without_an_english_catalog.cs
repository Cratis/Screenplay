// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_placeholders_differ_without_an_english_catalog : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.nb.strings", "title = \"{name} {date}\""),
        new("app.de.strings", "title = \"{name}\"")]);

    [Fact]
    void should_compare_against_the_first_locale_in_ordinal_order() =>
        _diagnostics.Single().Arguments.ShouldEqual(DiagnosticArguments.Empty
            .With("key", DiagnosticArgument.Text("title"))
            .With("locale", DiagnosticArgument.Text("nb"))
            .With("reference", DiagnosticArgument.Text("de"))
            .With("extra", DiagnosticArgument.Text("date")));
}
