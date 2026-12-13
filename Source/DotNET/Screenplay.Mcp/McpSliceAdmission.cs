// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Screenplay.Mcp;

sealed class McpSliceAdmission
{
    const int MaximumEntries = McpWorkspaceOperations.MaximumOperations;
    static readonly string[] _fields = ["sliceAddress", "sourceRevision", "toolVersion", "targetVersion", "status"];
    readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    readonly string? _toolVersion;
    readonly string? _targetVersion;

    internal McpSliceAdmission(JsonElement arguments)
    {
        _toolVersion = McpJson.OptionalString(arguments, "expectedToolVersion");
        _targetVersion = McpJson.OptionalString(arguments, "expectedTargetVersion");
        if (!arguments.TryGetProperty("admission", out var entries)) return;
        if (entries.GetArrayLength() > MaximumEntries) throw new McpFailure($"Admission accepts at most {MaximumEntries} entries.", -32602);

        foreach (var value in entries.EnumerateArray())
        {
            McpJson.ValidateObject(value, _fields, _fields);
            var address = McpJson.RequiredString(value, "sliceAddress");
            var entry = new Entry(
                McpJson.RequiredString(value, "sourceRevision"),
                McpJson.RequiredString(value, "toolVersion"),
                McpJson.RequiredString(value, "targetVersion"),
                McpJson.RequiredString(value, "status"));
            if (entry.Status is not ("pass" or "fail" or "skipped"))
                throw new McpFailure("Admission status must be pass, fail or skipped.", -32602);
            if (!_entries.TryAdd(address, entry))
                throw new McpFailure("Admission evidence must have unique slice addresses.", -32602);
        }
    }

    internal static JsonObject Schema()
    {
        var properties = new JsonObject
        {
            ["sliceAddress"] = McpAstSchemas.String(),
            ["sourceRevision"] = McpAstSchemas.String(),
            ["toolVersion"] = McpAstSchemas.String(),
            ["targetVersion"] = McpAstSchemas.String(),
            ["status"] = McpAstSchemas.Choice("pass", "fail", "skipped")
        };
        return McpAstSchemas.Array(McpAstSchemas.Object(properties, _fields));
    }

    internal McpReadinessStep ForSlice(string address, string revision)
    {
        const string step = "stageAdmission";
        if (!_entries.TryGetValue(address, out var entry)) return McpReadinessStep.Unknown(step, "No caller-supplied Stage admission for this slice.");
        if (_toolVersion is null || _targetVersion is null) return McpReadinessStep.Unknown(step, "Both expected Stage versions are required to match admission evidence.");
        if (entry.SourceRevision != revision) return McpReadinessStep.Unknown(step, "Stage admission does not match the snapshot source revision.");
        if (entry.ToolVersion != _toolVersion || entry.TargetVersion != _targetVersion) return McpReadinessStep.Unknown(step, "Stage admission does not match the expected tool and target versions.");
        if (entry.Status == "skipped") return McpReadinessStep.Unknown(step, "Stage admission was skipped for this slice.");

        var evidence = new { provenance = "caller-supplied", entry.SourceRevision, entry.ToolVersion, entry.TargetVersion };
        var reason = entry.Status == "fail" ? "Caller-supplied Stage admission rejected this slice." : null;
        return new(step, entry.Status, evidence, reason);
    }

    sealed record Entry(string SourceRevision, string ToolVersion, string TargetVersion, string Status);
}
