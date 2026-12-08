// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_a_catalog_has_no_locale : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.en.strings", "title = \"Title\""),
        new("app.strings", "body = \"{missing\"")]);

    [Fact] void should_check_value_syntax_without_comparing_families() => _diagnostics.Single().Code.ShouldEqual("PLAY1189");
    [Fact] void should_omit_the_locale_argument() => _diagnostics.Single().Arguments.ContainsKey("locale").ShouldBeFalse();
}
