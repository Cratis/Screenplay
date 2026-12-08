// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Strings.for_StringsCatalogValidator;

public class when_keys_differ_across_families : Specification
{
    IReadOnlyList<Diagnostic> _diagnostics;

    void Because() => _diagnostics = StringsCatalogValidator.Validate([
        new("views/app.en.strings", "title = \"Title\""),
        new("mail/app.nb.strings", "subject = \"Emne\""),
        new("mail/other.en.strings", "body = \"Body\"")]);

    [Fact] void should_not_compare_keys_across_directories_or_base_names() => _diagnostics.ShouldBeEmpty();
}
