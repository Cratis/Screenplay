// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp.for_McpToolSchemas;

public class when_discovering_address_kinds : Specification
{
    [Fact]
    void should_keep_the_published_address_kind_choices()
    {
        var choices = McpToolSchemas.Address()["properties"]!["kind"]!["enum"]!.AsArray();

        choices.Select(choice => choice!.GetValue<string>()).ShouldEqual(
        [
            "Application", "Module", "Feature", "Slice", "Concept", "CompositeType", "Property", "Command",
            "EventContract", "ReadModel", "Projection", "Query", "Specification", "QueryArgument", "Trigger",
            "Reaction", "Capture", "EventSource", "EventStream", "Screen", "System"
        ]);
    }
}
