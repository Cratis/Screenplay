// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_catalogs_agree : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.en.strings", "// {count} is the number of invoices\ntitle = \"{count, plural, one {One for {name}} other {# for {name}}}\""),
        new("app.nb.strings", "// Behold {count}\ntitle = \"{count, plural, one {Én for {name}} other {# for {name}}}\"")]);

    [Fact] void should_not_report_any_diagnostics() => _diagnostics.ShouldBeEmpty();
}
