// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_choice_argument_names_differ : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("app.en.strings", "title = \"{count, plural, one {One} other {#}}\""),
        new("app.nb.strings", "title = \"{number, plural, one {Én} other {#}}\"")]);

    [Fact] void should_report_the_difference() => _diagnostics.Single().Code.ShouldEqual("PLAY1188");
}
