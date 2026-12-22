// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp;

static class McpNotesArguments
{
    internal static string State(JsonElement arguments) => Selection(arguments, "state", "open", ["open", "resolved", "orphaned", "all"]);
    internal static string View(JsonElement arguments) => Selection(arguments, "view", "items", ["items", "findings", "evidence", "evidence-gaps"]);

    internal static string[]? EvidenceIds(JsonElement arguments)
    {
        if (!arguments.TryGetProperty("evidenceIds", out var value)) return null;
        const string message = "evidenceIds must be an array of at most 10000 nonempty strings.";
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > 10000) throw new McpFailure(message, -32602);

        var ids = new List<string>(value.GetArrayLength());
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || item.GetString() is not { Length: > 0 } id) throw new McpFailure(message, -32602);
            ids.Add(id);
        }

        return [.. ids];
    }

    static string Selection(JsonElement arguments, string name, string fallback, string[] choices)
    {
        var value = McpJson.OptionalString(arguments, name) ?? fallback;
        if (!choices.Contains(value, StringComparer.Ordinal)) throw McpFailure.UnsupportedValue(name, value, choices);
        return value;
    }
}
