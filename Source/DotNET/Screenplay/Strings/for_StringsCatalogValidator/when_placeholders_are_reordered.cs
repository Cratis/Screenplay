// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_placeholders_are_reordered : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.en.strings", "title = \"{name} {date}\""),
        new("app.nb.strings", "title = \"{date} {name}\"")]);

    [Fact] void should_accept_the_same_names_in_a_different_order() => _diagnostics.ShouldBeEmpty();
}
