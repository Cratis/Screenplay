// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_discovering_tool_descriptions : Specification
{
    JsonArray _tools = null!;

    void Because() => _tools = McpContract.DescribeTools();

    [Fact]
    void should_fit_every_registered_tool_description_within_the_client_budget() => _tools
        .Where(tool => tool!["description"]!.GetValue<string>().Length > 600)
        .Select(tool => tool!["name"]!.GetValue<string>())
        .ShouldBeEmpty();
}
