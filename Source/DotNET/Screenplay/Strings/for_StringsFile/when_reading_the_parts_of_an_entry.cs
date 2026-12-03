// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsFile;

public class when_reading_the_parts_of_an_entry : Specification
{
    const string Source =
        """
        invoices.registered = "Invoice {number} uses '{'braces'}' and it''s fine"
        """;

    IReadOnlyList<StringsPart> _parts;

    void Because() => _parts = StringsFile.Parse(Source).Entries.Single().Parts();

    [Fact] void should_return_the_text_and_placeholders_in_order() => _parts.SequenceEqual([new StringsText("Invoice "), new StringsPlaceholder("number"), new StringsText(" uses {braces} and it's fine")]).ShouldBeTrue();
}
