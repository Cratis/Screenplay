// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_parsing_a_malformed_value : Specification
{
    [Theory]
    [InlineData("Invoice {number", 8)]
    [InlineData("Invoice number}", 14)]
    [InlineData("Invoice {} registered", 8)]
    [InlineData("{count, number}", 0)]
    [InlineData("{date, time, short}", 0)]
    [InlineData("{outer {inner}}", 0)]
    [InlineData("bad {count, plural, one {# item}", 4)]
    [InlineData("bad {count, plural, other {hi {name}", 26)]
    [InlineData("bad {count, plural, other {hi {bad {name}}}}", 30)]
    [InlineData("bad {n, plural, what {X} other {Y}}", 16)]
    [InlineData("bad {n, plural, other {X} other {Y}}", 26)]
    [InlineData("bad {n, plural, other {'<#}}", 23)]
    [InlineData("bad {n, plural, offset:1 other {Y}}", 16)]
    [InlineData("bad {n, plural, offset: 1 other {Y}}", 16)]
    [InlineData("bad {n, plural, =01 {X} other {Y}}", 16)]
    [InlineData("bad {n, plural, =-0 {X} other {Y}}", 16)]
    [InlineData("{n, select, =0 {X} other {Y}}", 12)]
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
