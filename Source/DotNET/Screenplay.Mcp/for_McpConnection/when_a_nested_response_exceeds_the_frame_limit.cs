// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_a_nested_response_exceeds_the_frame_limit : given.a_dynamic_connection
{
    Exception? _failure;
    string _output = null!;

    void Because()
    {
        const string start = """
            {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{"roots":{"listChanged":true}},"clientInfo":{"name":"spec","version":"1"}}}
            {"jsonrpc":"2.0","method":"notifications/initialized"}

            """;
        const string next = /*lang=json,strict*/ "\n{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"ping\"}\n";
        using var input = new StringReader(start + new string(' ', McpConnection.MaximumRequestCharacters + 1) + next);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var log = new StringWriter(CultureInfo.InvariantCulture);
        Connection.Log = log;

        _failure = Record.Exception(() => Connection.Run(input, output));
        _output = output.ToString();
    }

    [Fact] void should_propagate_a_fatal_transport_failure_to_the_host() => _failure.ShouldBeOfExactType<McpFailure>();
    [Fact] void should_stop_after_initialization_and_the_roots_request() => _output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.ShouldEqual(2);
}
