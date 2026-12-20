// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Mcp;

/// <summary>
/// The exception that is thrown when an MCP request cannot be admitted or completed.
/// </summary>
/// <param name="message">The reason for rejection.</param>
/// <param name="code">The JSON-RPC error code, or zero for a tool execution failure.</param>
public sealed class McpFailure(string message, int code = 0) : Exception(message)
{
    /// <summary>
    /// Gets the stable failure discriminator; messages are not machine-readable identifiers.
    /// </summary>
    public string FailureKind { get; init; } = code switch
    {
        -32700 => "InvalidJson",
        -32600 => "InvalidRequest",
        -32601 => "UnknownMethod",
        -32602 => "InvalidArguments",
        _ => "RequestFailed"
    };

    internal int Code { get; } = code;

    internal bool IsTransportFailure { get; init; }

    /// <summary>
    /// Creates the refusal for a value outside a closed set, naming the rejected value and every accepted one.
    /// </summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The rejected value, shortened when long.</param>
    /// <param name="choices">The accepted values.</param>
    /// <returns>An invalid-arguments failure.</returns>
    internal static McpFailure UnsupportedValue(string name, string? value, IEnumerable<string> choices)
    {
        const int shownLength = 64;
        var shown = "null";
        if (value is not null) shown = value.Length > shownLength ? $"'{value[..shownLength]}...'" : $"'{value}'";
        return new($"Unsupported value for '{name}': {shown}. Use one of: {string.Join(", ", choices)}.", -32602);
    }
}
