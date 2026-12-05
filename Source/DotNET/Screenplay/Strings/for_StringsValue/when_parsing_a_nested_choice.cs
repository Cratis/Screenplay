// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_parsing_a_nested_choice : Specification
{
    StringsChoice _plural;
    StringsChoice _select;

    void Because()
    {
        _plural = (StringsChoice)StringsValue.Parse("{count, plural, other {# {kind, select, invoice {invoice # for {customer}} other {items}} (#)}}").Single();
        _select = (StringsChoice)_plural.Branches["other"][2];
    }

    [Fact] void should_keep_the_nested_choice_in_the_plural_message() => _plural.Branches["other"].SequenceEqual([new StringsPluralNumber(), new StringsText(" "), _select, new StringsText(" ("), new StringsPluralNumber(), new StringsText(")")]).ShouldBeTrue();
    [Fact] void should_keep_the_nested_argument_name() => _select.Name.ShouldEqual("kind");
    [Fact] void should_keep_the_nested_argument_kind() => _select.Kind.ShouldEqual(StringsChoiceKind.Select);
    [Fact] void should_parse_the_nested_message_with_its_own_number_context() => _select.Branches["invoice"].SequenceEqual([new StringsText("invoice # for "), new StringsPlaceholder("customer")]).ShouldBeTrue();
}
