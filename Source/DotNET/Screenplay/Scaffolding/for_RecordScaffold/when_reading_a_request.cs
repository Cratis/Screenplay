// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Scaffolding.for_RecordScaffold;

public class when_reading_a_request
{
    [Theory]
    [InlineData("room", new[] { "name:String" }, null, null)]
    [InlineData("Room", new string[0], null, null)]
    [InlineData("Room", new[] { "name" }, null, null)]
    [InlineData("Room", new[] { "name:String", "name:Int" }, null, null)]
    [InlineData("Room", new[] { "id:Uuid" }, null, null)]
    [InlineData("Room", new[] { "name?:String" }, null, null)]
    [InlineData("Room", new[] { "name:String?" }, null, null)]
    [InlineData("Room", new[] { "name:String" }, null, new[] { "edit", "list" })]
    [InlineData("Room", new[] { "name:String" }, null, new[] { "add", "list" })]
    [InlineData("Room", new[] { "name:String" }, "nothing", null)]
    [InlineData("Room", new[] { "name:String" }, null, new[] { "add", "list", "screen", "archive" })]
    void should_refuse_input_the_scaffold_cannot_write(string name, string[] properties, string? search, string[]? slices) =>
        RecordScaffoldRequest.TryCreate(name, properties, [], search is null ? [] : [search], slices ?? [], null, null, null, out _, out _).ShouldBeFalse();
}
