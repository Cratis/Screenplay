// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Strings.for_StringsValue;

public class when_collecting_argument_names : Specification
{
    const string Value = "{customer}: {count, plural, one {{reference}} other {# {kind, select, paid {{customer}} other {{0}}}}}";

    IReadOnlySet<string> _names;

    void Because() => _names = StringsValue.GetPlaceholderNames(StringsValue.Parse(Value));

    [Fact] void should_include_the_distinct_names_from_every_level_and_branch() => _names.SetEquals(["customer", "count", "reference", "kind", "0"]).ShouldBeTrue();
}
