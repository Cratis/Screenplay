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
    void should_fail_at_the_offending_brace(string value, int position) =>
        ((InvalidStringsValue)Catch.Exception(() => StringsValue.Parse(value))).Position.ShouldEqual(position);
}
