// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding.for_RecordScaffold;

public class when_pluralizing_a_name
{
    [Theory]
    [InlineData("Room", "Rooms")]
    [InlineData("Category", "Categories")]
    [InlineData("Box", "Boxes")]
    void should_derive_the_plural_for_the_record(string name, string expected) =>
        RecordScaffoldRequest.Pluralize(name).ShouldEqual(expected);
}
