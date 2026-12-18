// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Screenplay.Semantics;

namespace Cratis.Screenplay.Mcp;

static class McpToolSchemas
{
    static readonly Dictionary<(string Tool, string Property), string> _describedArguments = new()
    {
        [("run-specifications", "proposalId")] = "Outstanding proposal from this connection. Runs its retained candidate and identity catalog without refreshing, applying or mutating it; an externally changed base does not replace the snapshot.",
        [(McpMigration.ToolName, "from")] = "The Screenplay version the documents are written in, as a major such as \"5\".",
        [(McpMigration.ToolName, "to")] = "The Screenplay version to end at; defaults to the compiler's version.",
        [(McpMigration.ToolName, "document")] = "A root-relative .play path to migrate alone. Other documents are compiled as they are and their diagnostics, if any, are returned outside files. With document, the result carries the migrated source.",
        [(McpVisualization.ToolName, "knownRevision")] = "The revision returned with the board's base documents. Ignored with proposalId or sketch.",
        [("run-specifications", "expectedSourceRevision")] = "Echo sourceRevision from the first execution response on continuation. With proposalId, pins the candidate source rather than the current model."
    };

    static readonly Dictionary<string, Func<JsonObject>> _propertyAdditionArguments = new(StringComparer.Ordinal)
    {
        ["owner"] = McpAstSchemas.Handle,
        ["optional"] = () => new() { ["type"] = "boolean", ["default"] = false },
        ["hops"] = () => McpAstSchemas.Array(PropertyHop())
    };

    internal static JsonObject For(McpToolDefinition tool)
    {
        var properties = new JsonObject();
        foreach (var property in tool.Properties)
        {
            properties[property] = Argument(tool.Name, property);
        }

        var schema = McpAstSchemas.Object(properties, tool.Required);
        if (tool.Name == "propose")
        {
            schema["oneOf"] = new JsonArray(
                new JsonObject { ["required"] = new JsonArray("operations") },
                new JsonObject { ["required"] = new JsonArray("operation") });
        }

        if (tool.Name == "propose-ast")
        {
            properties["operations"]!["description"] = "For a synthetic audit fixture, add a SpecificationIdentitySyntax to the specification's singular givenIdentity member without an index. Supply at least one of subject, name and userName as a string. This does not set givenCaller.";
        }

        if (tool.Name == "expand-layout")
        {
            schema["if"] = new JsonObject { ["properties"] = new JsonObject { ["validation"] = new JsonObject { ["const"] = "Authoring" } }, ["required"] = new JsonArray("validation") };
            schema["then"] = new JsonObject { ["required"] = new JsonArray("formatting") };
        }

        if (tool.Name == "read-workspace")
        {
            properties["view"]!["description"] = "Source detail views return compact-header-v1, not full syntax: header metadata sizes and AST/source read pointers, then actual-parent child pages. Source pages enforce item and serialized-byte bounds; continue from nextOffset.";
            schema["if"] = new JsonObject { ["properties"] = new JsonObject { ["view"] = new JsonObject { ["enum"] = new JsonArray("executable-model", "api-description", "ui-contract", "capability-manifest") } }, ["required"] = new JsonArray("view") };
            schema["then"] = new JsonObject { ["properties"] = new JsonObject { ["limit"] = Limit(192 * 1024) } };
            schema["else"] = new JsonObject { ["properties"] = new JsonObject { ["limit"] = Limit(200) } };
            schema["allOf"] = new JsonArray(
                new JsonObject
                {
                    ["if"] = new JsonObject { ["properties"] = new JsonObject { ["view"] = new JsonObject { ["const"] = "handler-intent-details" } }, ["required"] = new JsonArray("view") },
                    ["then"] = new JsonObject { ["required"] = new JsonArray("requirementId") }
                },
                new JsonObject
                {
                    ["if"] = new JsonObject { ["properties"] = new JsonObject { ["view"] = new JsonObject { ["const"] = "named-rule-intent-details" } }, ["required"] = new JsonArray("view") },
                    ["then"] = new JsonObject { ["oneOf"] = new JsonArray(new JsonObject { ["required"] = new JsonArray("subject") }, new JsonObject { ["required"] = new JsonArray("requirementId") }) }
                },
                new JsonObject
                {
                    ["if"] = new JsonObject { ["properties"] = new JsonObject { ["view"] = McpAstSchemas.Choice("operation-intent-details", "system-intent-details", "event-source-details", "event-stream-details") }, ["required"] = new JsonArray("view") },
                    ["then"] = new JsonObject { ["required"] = new JsonArray("authoringKey") }
                });
        }

        if (tool.Name == "propose-repair")
        {
            schema["if"] = new JsonObject { ["properties"] = new JsonObject { ["diagnosticCode"] = new JsonObject { ["const"] = "PLAY0470" } }, ["required"] = new JsonArray("diagnosticCode") };
            schema["then"] = new JsonObject { ["required"] = new JsonArray("destinationIntent"), ["properties"] = new JsonObject { ["pinRepairEvidence"] = new JsonObject { ["const"] = false }, ["formatting"] = new JsonObject { ["const"] = "CanonicalizeTouchedDocuments" } }, ["not"] = new JsonObject { ["required"] = new JsonArray("expectedRepairEvidenceRevision") } };
            schema["else"] = new JsonObject { ["not"] = new JsonObject { ["required"] = new JsonArray("destinationIntent") } };
        }

        if (tool.Name == "propose-property")
        {
            schema["allOf"] = new JsonArray(
                PropertyAction("rename", "target", "expectedName", "newName"),
                PropertyAction("remove", "target", "expectedName"),
                PropertyAction("add", "owner", "expectedOwnerName", "name", "type"));
        }

        if (tool.Name == "read-proposal")
        {
            schema["if"] = new JsonObject { ["properties"] = new JsonObject { ["view"] = McpAstSchemas.Choice("before", "after") }, ["required"] = new JsonArray("view") };
            schema["then"] = new JsonObject { ["required"] = new JsonArray("documentId") };
            schema["else"] = new JsonObject { ["properties"] = new JsonObject { ["limit"] = Limit(200) } };
        }

        if (tool.Name == "semantic-diff")
        {
            schema["allOf"] = new JsonArray(SourceSelection("before"), SourceSelection("after"));
            properties["beforeWorkspaceJson"]!["description"] = "Complete canonical UTF-8 export-workspace JSON for the baseline, decoded and reassembled from export pages; not a Git ref or path.";
            properties["afterWorkspaceJson"]!["description"] = "Complete canonical UTF-8 export-workspace JSON for the candidate, with the same application identity; not a Git ref or path.";
            properties["expectedSourceRevision"]!["description"] = "Echo the ordered-pair sourceRevision on continuation. Both source revisions are pinned, including catalogs and exact source; sources reload on each page and a change refuses continuation as stale.";
        }

        return schema;
    }

    internal static JsonObject Argument(string tool, string property) =>
        (_describedArguments.TryGetValue((tool, property), out var description) ? new JsonObject { ["type"] = "string", ["description"] = description } : null) ??
        McpNotesSchemas.Argument(tool, property) ?? PropertyArgument(tool, property) ?? RecordsArgument(tool, property) ?? StandardArgument(tool, property);

    internal static JsonObject Address()
    {
        var part = new JsonObject
        {
            ["kind"] = McpAstSchemas.Choice([.. Enum.GetNames<SemanticAddressPartKind>().Where(name => name != nameof(SemanticAddressPartKind.Unknown))]),
            ["key"] = McpAstSchemas.String()
        };
        var parts = McpAstSchemas.Array(McpAstSchemas.Object(part, "kind", "key"));
        parts["minItems"] = 1;
        parts["maxItems"] = 128;
        var address = new JsonObject
        {
            ["kind"] = McpAstSchemas.Choice([.. Enum.GetNames<SemanticKind>().Where(name => name is not (nameof(SemanticKind.Unknown) or nameof(SemanticKind.Workflow) or nameof(SemanticKind.WorkflowNode)))]),
            ["parts"] = parts
        };
        return McpAstSchemas.Object(address, "kind", "parts");
    }

    static JsonObject? PropertyArgument(string tool, string property)
    {
        if (tool != "propose-property") return null;
        return property switch
        {
            "action" => McpAstSchemas.Choice("add", "rename", "remove"),
            "alsoRename" or "alsoRemove" => McpAstSchemas.Array(McpAstSchemas.Object(new JsonObject { ["target"] = McpAstSchemas.Handle(), ["expectedName"] = McpAstSchemas.String() }, "target", "expectedName")),
            _ => _propertyAdditionArguments.TryGetValue(property, out var argument) ? argument() : null
        };
    }

    static JsonObject? RecordsArgument(string tool, string property)
    {
        if (tool != "propose-records") return null;
        return property switch
        {
            "name" or "into" or "module" or "feature" or "plural" => McpAstSchemas.String(),
            "properties" => new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "string", ["description"] = "A name:Type token, such as capacity:Int." },
                ["minItems"] = 1
            },
            "references" or "search" => McpAstSchemas.Array(McpAstSchemas.String()),
            "slices" => McpAstSchemas.Array(McpAstSchemas.Choice([.. Scaffolding.RecordScaffoldRequest.AllSlices])),
            _ => null
        };
    }

    static JsonObject StandardArgument(string tool, string property) => property switch
    {
        "before" or "after" when tool == "semantic-diff" => RevisionSource(),
        "includeAgentExposure" or "includeTestOnly" or "includeContent" or "includeExecution" or "eventNeverPersisted" or "newGeneration" or "pinRepairEvidence" or "screens" or "verbose" => new() { ["type"] = "boolean", ["default"] = false },
        "admission" when tool == "slice-readiness" => McpSliceAdmission.Schema(),
        "descendants" => new() { ["type"] = "boolean", ["default"] = tool != "dependencies" },
        "destinationIntent" when tool == "propose-repair" => McpDestinationIntent.Schema(),
        "line" when tool == "propose-repair" || tool == "read-occurrences" => new() { ["type"] = "integer", ["minimum"] = 1 },
        "column" when tool == "read-occurrences" => new() { ["type"] = "integer", ["minimum"] = 1 },
        "offset" => McpAstSchemas.Integer(),
        "eventFanOutThreshold" or "propertyFanInThreshold" when tool == "find-modeling-smells" => new() { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = 200, ["default"] = 5 },
        "evidenceLimit" when tool == "dependency-graph" => new() { ["type"] = "integer", ["minimum"] = 0, ["maximum"] = 20, ["default"] = 3 },
        "kinds" when tool == "dependency-graph" => McpAstSchemas.Array(McpAstSchemas.Choice(Dependencies.DependencyGraph.Kinds)),
        "from" when tool == "dependency-graph" => McpAstSchemas.Choice("slice", "feature", "module"),
        "to" when tool == "dependency-graph" => McpAstSchemas.Choice("slice", "feature", "module", "context"),
        "view" when tool == "dependency-graph" => McpAstSchemas.Choice("edges", "cycles", "order", "unresolved", "declarations"),
        "limit" => Limit(tool == "export-workspace" || tool == "read-proposal" || tool == "read-document" || tool == "merged-document" || tool == "workspace-state" || tool == "read-workspace" ? 192 * 1024 : 200),
        "operations" when tool == "propose-ast" => McpAstSchemas.Array(McpAstSchemas.Operations()),
        "operations" => McpAstSchemas.Array(JsonNode.Parse(McpWorkspaceOperations.Schema.GetRawText())!),
        "documents" => McpAstSchemas.Array(McpAstSchemas.Documents(tool == "propose-source")),
        "sketch" => McpVisualization.SketchSchema(),
        "target" or "newParent" when tool == "propose-move" => Address(),
        "targetHandle" or "newParentHandle" => McpAstSchemas.Handle(),
        "target" or "subject" => McpAstSchemas.Handle(),
        "semanticRenames" or "eventRenames" => McpAstSchemas.Array(Rename()),
        "retiredSemanticAddresses" or "retiredEventAddresses" => McpAstSchemas.Array(Address()),
        "formatting" => Formatting(tool),
        "validation" => McpAstSchemas.Choice("Authoring", "Executable"),
        "referencePolicy" => McpAstSchemas.Choice("Safe", "Draft"),
        "view" when tool == "workspace-state" => McpAstSchemas.Choice("status", "persisted", "before", "after"),
        "layout" => McpAstSchemas.Choice("single", "module", "feature", "slice"),
        "match" => McpAstSchemas.Choice("exact", "prefix", "contains"),
        "direction" when tool == "trace-lineage" => McpAstSchemas.Choice(McpLineageDirections.Names),
        "direction" => McpAstSchemas.Choice("incoming", "outgoing"),
        "view" when tool == "describe-application" => McpAstSchemas.Choice("summary", "children", "declarations"),
        "view" when tool == "declaration-details" => McpAstSchemas.Choice("summary", "properties", "occurrences", "commands", "specifications", "produces", "response", "inputs", "phases", "values", "cases", "streams", "route", "dependencies", "syntax"),
        "view" when tool == "merged-document" => McpAstSchemas.Choice("source", "syntax", "both"),
        "view" when tool == "read-workspace" => McpAstSchemas.Choice("documents", "semantics", "eventContracts", "diagnostics", "executable-diagnostics", "implementation-requirements", "handler-intents", "handler-intent-details", "named-rule-intents", "named-rule-intent-details", "operation-intents", "operation-intent-details", "system-intents", "system-intent-details", "ordered-productions", "event-sources", "event-streams", "event-source-details", "event-stream-details", "command-routes", "event-source-diagnostics", "typed-contexts", "source-map", "repairs", "repair-intents", "executable-model", "api-description", "ui-contract", "capability-manifest"),
        "view" when tool == "read-proposal" => McpAstSchemas.Choice("changes", "before", "after", "diagnostics", "executable-diagnostics", "implementation-requirements", "typed-contexts", "dropped-comments", "semantic-diff", "agent-exposure-diff", "notes", "release-baseline", "production-destinations", "production-destination-identities"),
        "view" when tool == "read-ast" => McpAstSchemas.Choice("nodes", "children"),
        _ => McpAstSchemas.String()
    };

    static JsonObject Formatting(string tool) => tool switch
    {
        "propose-source" => SourceFormatting(),
        "propose-repair" => McpAstSchemas.Choice("CanonicalizeTouchedDocuments", "PreserveTrivia"),
        "propose-extract-inline-event" or "propose-inline-event" or "propose-number-enum-members" => McpAstSchemas.Choice("CanonicalizeTouchedDocuments"),
        _ => McpAstSchemas.Choice("CanonicalizeTouchedDocuments", "PreserveExactSource", "PreserveTrivia")
    };

    static JsonObject SourceFormatting()
    {
        var schema = McpAstSchemas.Choice("CanonicalizeTouchedDocuments", "PreserveExactSource", "PreserveTrivia");
        schema["description"] = "PreserveExactSource writes your source text as supplied, including structural edits, comments, spacing and line endings; replacements retain the original BOM policy and creations use encoding. CanonicalizeTouchedDocuments reprints touched documents canonically. PreserveTrivia patches supported bounded changes and refuses structural changes.";
        return schema;
    }

    static JsonObject PropertyHop()
    {
        var schema = McpAstSchemas.Object(new JsonObject { ["at"] = McpAstSchemas.Handle(), ["name"] = McpAstSchemas.String(), ["value"] = McpAstSchemas.String() }, "at");
        schema["oneOf"] = new JsonArray(new JsonObject { ["required"] = new JsonArray("name") }, new JsonObject { ["required"] = new JsonArray("value") });
        return schema;
    }

    static JsonObject PropertyAction(string action, params string[] required) => new()
    {
        ["if"] = new JsonObject { ["properties"] = new JsonObject { ["action"] = new JsonObject { ["const"] = action } }, ["required"] = new JsonArray("action") },
        ["then"] = new JsonObject { ["required"] = new JsonArray([.. required.Select(name => (JsonNode?)JsonValue.Create(name))]) }
    };

    static JsonObject RevisionSource()
    {
        var properties = new JsonObject
        {
            ["workspace"] = McpAstSchemas.Choice("active"),
            ["path"] = McpAstSchemas.String(),
            ["workspaceJson"] = McpAstSchemas.String()
        };
        var schema = McpAstSchemas.Object(properties);
        schema["description"] = "Select exactly one source: the open workspace, a read-only model folder/worktree path admitted like open-workspace, or a complete canonical export. Relative paths use the server working directory; Git refs are not resolved.";
        schema["oneOf"] = new JsonArray(
            new JsonObject { ["required"] = new JsonArray("workspace") },
            new JsonObject { ["required"] = new JsonArray("path") },
            new JsonObject { ["required"] = new JsonArray("workspaceJson") });

        return schema;
    }

    static JsonObject SourceSelection(string side) => new()
    {
        ["oneOf"] = new JsonArray(
            new JsonObject { ["required"] = new JsonArray(side) },
            new JsonObject { ["required"] = new JsonArray($"{side}WorkspaceJson") })
    };

    static JsonObject Limit(int maximum) => new() { ["type"] = "integer", ["minimum"] = 1, ["maximum"] = maximum };

    static JsonObject Rename()
    {
        var properties = new JsonObject
        {
            ["previousAddress"] = Address(),
            ["currentAddress"] = Address()
        };
        return McpAstSchemas.Object(properties, "previousAddress", "currentAddress");
    }
}
