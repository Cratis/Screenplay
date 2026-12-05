// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_parsing : Specification
{
    // The expected parts are written with '|' between parts and a placeholder as <name>.
    [Theory]
    [InlineData("", "")]
    [InlineData("Invoices", "Invoices")]
    [InlineData("Invoice {number} registered", "Invoice |<number>| registered")]
    [InlineData("{first}{second}", "<first>|<second>")]
    [InlineData("{ number }", "<number>")]
    [InlineData("{0} of {total_count}", "<0>| of |<total_count>")]
    [InlineData("{32767}", "<32767>")]
    [InlineData("{\t number\u2028}", "<number>")]
    [InlineData("It''s <{name}>", "It's <|<name>|>")]
    [InlineData("'{'<", "{<")]
    [InlineData("''<", "'<")]
    [InlineData("Use '{'name'}' here", "Use {name} here")]
    [InlineData("Use '{name}' for {name}", "Use {name} for |<name>")]
    [InlineData("Don't stop", "Don't stop")]
    [InlineData("Reference '#' {number}", "Reference '#' |<number>")]
    [InlineData("It''s {name}''s", "It's |<name>|'s")]
    [InlineData("'{it''s}'", "{it's}")]
    [InlineData("open '{ to the end", "open { to the end")]
    [InlineData("ends with '", "ends with '")]
    void should_return_the_parts_in_order(string value, string expected) =>
        string.Join('|', StringsValue.Parse(value).Select(Describe)).ShouldEqual(expected);

    static string Describe(StringsPart part) => part switch
    {
        StringsPlaceholder placeholder => $"<{placeholder.Name}>",
        StringsText text => text.Text,
        _ => part.ToString()
    };
}
