// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_parsing_quoted_text_in_a_branch : Specification
{
    [Theory]
    [InlineData("plural", "Use '{name}' and '#'; it''s literal", "Use {name} and #; it's literal")]
    [InlineData("selectordinal", "Use '{name}' and '#'; it''s literal", "Use {name} and #; it's literal")]
    [InlineData("select", "Use '{name}' and '#'; it''s literal", "Use {name} and '#'; it's literal")]
    void should_return_one_literal_text_part(string kind, string branch, string expected)
    {
        var choice = (StringsChoice)StringsValue.Parse($"{{name, {kind}, other {{{branch}}}}}").Single();
        choice.Branches["other"].Single().ShouldEqual(new StringsText(expected));
    }
}
