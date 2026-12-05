// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_parsing_a_choice_without_other : Specification
{
    [Theory]
    [InlineData("bad {n, plural, one {# item}}", 4)]
    [InlineData("bad {n, select, invoice {Invoice}}", 4)]
    [InlineData("bad {n, selectordinal, two {#nd}}", 4)]
    [InlineData("bad {count, plural, other {{kind, select, a {X}}}}", 27)]
    void should_fail_at_the_choice_opening_brace(string value, int position) =>
        ((InvalidStringsValue)Catch.Exception(() => StringsValue.Parse(value))).Position.ShouldEqual(position);
}
