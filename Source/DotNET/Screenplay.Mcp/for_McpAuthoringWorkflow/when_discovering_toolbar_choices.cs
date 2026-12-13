// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpAuthoringWorkflow;

public class when_discovering_toolbar_choices : given.an_authoring_connection
{
    void Establish() => Initialize();

    [Theory]
    [InlineData("ToolbarButtonSyntax")]
    [InlineData("ToolbarItemSyntax")]
    void should_discover_an_optional_array_of_property_choices(string kind)
    {
        var schema = Result("syntax-schema", new { kind });
        var choices = schema.GetProperty("properties").GetProperty("choices");
        choices.GetProperty("items").GetProperty("oneOf")[0].GetProperty("$ref").GetString().ShouldEqual("#/$defs/PropertyChoiceSyntax");
        schema.GetProperty("required").EnumerateArray().Select(member => member.GetString()).ShouldNotContain("choices");
        Result("syntax-schema", new { kind = "PropertyChoiceSyntax" }).GetProperty("required").EnumerateArray()
            .Select(member => member.GetString()).ShouldContainOnly("kind", "property", "query", "show");
    }
}
