// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_parsing_a_malformed_value : Specification
{
    [Theory]
    [InlineData("Invoice {number", 8)]
    [InlineData("Invoice number}", 14)]
    [InlineData("Invoice {} registered", 8)]
    [InlineData("{count, plural, one {# item} other {# items}}", 0)]
    [InlineData("{outer {inner}}", 0)]
    [InlineData("'{'quoted'}' then }", 18)]
    [InlineData("'<{name}'", 0)]
    [InlineData("{name} '> next", 7)]
    [InlineData("{\u00A0name\u00A0}", 0)]
    [InlineData("{name\u200E}", 0)]
    [InlineData("{name\u200F}", 0)]
    [InlineData("{00}", 0)]
    [InlineData("{01}", 0)]
    [InlineData("{32768}", 0)]
    [InlineData("{4294967296}", 0)]
    void should_fail_at_the_offending_character(string value, int position) =>
        ((InvalidStringsValue)Catch.Exception(() => StringsValue.Parse(value))).Position.ShouldEqual(position);
}
