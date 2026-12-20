// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Screenplay.Semantics.Execution;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Mcp;

sealed class McpTools
{
    readonly McpWorkspaces _workspaces;
    readonly McpSourceCache _sources = new();
    readonly Dictionary<string, Func<JsonElement, object>> _notesTools;

    internal McpTools(McpRoot? root = null, ISemanticBodyExecutionProviderFactory? provider = null, CancellationToken cancellationToken = default)
    {
        _workspaces = new(root, provider, cancellationToken);
        _notesTools = new(StringComparer.Ordinal)
        {
            ["list-model-notes"] = _workspaces.ListNotes,
            ["list-release-baseline"] = _workspaces.ListReleaseBaseline,
            ["propose-model-notes"] = _workspaces.ProposeNotes
        };
    }

    // Whether the server was started without a fixed root and chooses one per workspace.
    internal bool DynamicRoot => _workspaces.DynamicRoot;

    // The client roots a host advertises; the connection sets them once the host has answered roots/list.
    internal ImmutableArray<string> ClientRoots
    {
        get => _workspaces.ClientRoots;
        set => _workspaces.ClientRoots = value;
    }

    // The working directory a dynamic server falls back to; null means the process working directory.
    internal string? CurrentDirectoryHint
    {
        get => _workspaces.CurrentDirectoryHint;
        set => _workspaces.CurrentDirectoryHint = value;
    }

    // The Documents directory holding the per-user Screenplay folder; null means the current user's.
    internal string? DocumentsDirectoryHint
    {
        get => _workspaces.DocumentsDirectoryHint;
        set => _workspaces.DocumentsDirectoryHint = value;
    }

    // The root currently bound from a single client root, when it came from the host rather than a path.
    internal string? ClientDerivedRootPath => _workspaces.ClientDerivedRootPath;

    internal void CheckClientRootBinding() => _workspaces.CheckClientRootBinding();

    internal object Call(JsonElement parameters, bool visual = false)
    {
        McpJson.ValidateObject(parameters, ["name", "arguments", "_meta"], ["name"]);
        var name = McpJson.RequiredString(parameters, "name");
        var arguments = parameters.TryGetProperty("arguments", out var supplied) ? supplied : McpJson.Empty;
        McpToolCatalog.Validate(name, arguments, visual);
        try
        {
            object Execute() => name switch
            {
                "repair-capabilities" => McpRepairCapabilities.Read(),
                "semantic-diff" => McpRevisionDiff.Read(arguments, _workspaces),
                "syntax-schema" => Schema(arguments),
                "open-workspace" => _workspaces.Open(arguments),
                "run-specifications" => _workspaces.RunSpecifications(arguments),
                "workspace-state" => _workspaces.State(arguments),
                "recover-workspace" => _workspaces.Recover(arguments),
                "propose-rename" or "propose-move" or "propose-property" => Refactor(name, arguments),
                "propose-extract-inline-event" => _workspaces.ExtractInlineEvent(arguments),
                "propose-inline-event" => _workspaces.InlineEvent(arguments),
                "propose-number-enum-members" => _workspaces.NumberEnumMembers(arguments),
                "propose-records" => _workspaces.ProposeRecords(arguments),
                "read-workspace" => _workspaces.ReadWorkspace(arguments),
                "read-ast" => _workspaces.ReadAst(arguments),
                "read-occurrences" => _workspaces.ReadOccurrences(arguments),
                "propose" => _workspaces.Propose(arguments, false),
                "propose-ast" => _workspaces.ProposeAst(arguments),
                "propose-source" => _workspaces.ProposeAst(arguments, source: true),
                "propose-repair" => _workspaces.ProposeRepair(arguments),
                "expand-layout" => McpJson.OptionalString(arguments, "validation") == "Authoring" ? _workspaces.ProposeAst(arguments, true) : _workspaces.Propose(arguments, true),
                "read-proposal" => _workspaces.ReadProposal(arguments),
                "export-workspace" => _workspaces.ExportWorkspace(arguments),
                "discard-proposal" => _workspaces.DiscardProposal(arguments),
                "apply" => _workspaces.Apply(arguments),
                McpVisualization.ToolName => _workspaces.Visualize(arguments),
                _ => DispatchRead(name, arguments)
            };
            return _workspaces.WithReleaseBaseline(name, arguments, Execute);
        }
        catch (McpFailure failure) when (failure.Code != 0)
        {
            throw;
        }
        catch (Exception exception)
        {
            var unknown = name == "apply" ? "ApplyOutcomeUnknown" : "RequestFailed";
            return McpJson.ToolResult(
                _workspaces.WithRootBindingConflict(new
                {
                    success = false,
                    error = exception.GetType().Name,
                    message = exception.Message,
                    failureKind = exception switch { McpFailure failure => failure.FailureKind, InvalidSyntaxJson => nameof(InvalidSyntaxJson), _ => unknown }
                }),
                true);
        }
    }

    static object Schema(JsonElement arguments)
    {
        if (McpJson.OptionalString(arguments, "kind") is not { } kind)
            return McpJson.ToolResult(McpPaging.Page(SyntaxSchema.Kinds, arguments, $"syntax:{typeof(SyntaxJson).Assembly.GetName().Version}"));

        var schema = new Dictionary<string, object?>
        {
            ["description"] = $"Typed members for {kind} only. For each #/$defs/<Kind> reference, call syntax-schema with that kind. Syntax discovery does not establish executable admission (PLAY0268)."
        };
        foreach (var (name, value) in SyntaxSchema.ForKind(kind))
            schema.Add(name, value);
        return McpJson.ToolResult(schema);
    }

    object Refactor(string name, JsonElement arguments) => name switch
    {
        "propose-rename" => _workspaces.Rename(arguments),
        "propose-move" => _workspaces.Move(arguments),
        "propose-property" => _workspaces.Property(arguments),
        _ => throw new McpFailure($"Unknown tool '{name}'.", -32602)
    };

    object DispatchRead(string name, JsonElement arguments) => _notesTools.TryGetValue(name, out var read) ? read(arguments) : Read(name, arguments);

    object Read(string name, JsonElement arguments)
    {
        var root = _workspaces.ReadRoot();
        _workspaces.RefusePendingWorkspace();

        // Health and overview queries answer for a brand-new empty root too; every other read needs documents.
        var allowEmpty = string.Equals(name, "diagnostics", StringComparison.Ordinal) ||
            string.Equals(name, "describe-application", StringComparison.Ordinal);
        var documents = root.Read(allowEmpty);
        var snapshot = _sources.Read(documents);
        _workspaces.RefusePendingWorkspace();
        var expectedSource = McpJson.OptionalString(arguments, "expectedSourceRevision");
        if (McpJson.Integer(arguments, "offset", 0, 0, int.MaxValue) > 0 && expectedSource is null)
        {
            throw new McpFailure("Subsequent source pages require expectedSourceRevision from the first page.", -32602);
        }

        if (expectedSource is not null && expectedSource != snapshot.SourceRevision)
        {
            throw new McpFailure("StaleSourceRevision: source changed between read pages; start a new query.");
        }

        var value = name switch
        {
            "diagnostics" => McpModelQueries.Diagnostics(snapshot, documents.Length, arguments),
            "merged-document" => McpDocumentReads.Merged(snapshot, documents.Length, arguments),
            "read-document" => McpDocumentReads.Original(snapshot, documents, arguments),
            "search-declarations" => McpModelQueries.Search(snapshot, arguments),
            "declaration-details" => McpDeclarationDetails.Read(snapshot, arguments),
            "dependencies" => McpDependencyQueries.Read(snapshot, arguments),
            "dependency-graph" => McpDependencyGraphQueries.Read(snapshot, arguments),
            "find-declaration" => McpModelQueries.Find(snapshot, arguments),
            "find-references" => McpDependencyQueries.Legacy(snapshot, arguments),
            "recommend-layout" => McpLayoutRecommendation.Describe(snapshot, documents),
            "ui-profiles" => McpUiProfiles.Read(snapshot, arguments),
            "list-storylines" => McpStorylines.Read(snapshot, arguments),
            "find-fixtures" => McpFixtureQueries.Values(
                snapshot,
                McpJson.OptionalString(arguments, "specification"),
                McpJson.OptionalString(arguments, "role"),
                McpJson.OptionalString(arguments, "property"),
                McpJson.OptionalString(arguments, "value"),
                McpJson.Integer(arguments, "offset", 0, 0, int.MaxValue),
                McpJson.Integer(arguments, "limit", 50, 1, 200),
                McpJson.OptionalString(arguments, "scope"),
                McpJson.OptionalString(arguments, "document"),
                McpJson.OptionalString(arguments, "case")),
            "processing-record" => McpProcessingRecord.Read(snapshot, arguments),
            McpMigration.ToolName => McpMigration.Read(documents, arguments),
            "find-modeling-smells" => McpModelingSmells.Read(snapshot, arguments),
            "trace-lineage" => McpLineage.Read(snapshot, arguments),
            "find-specification-obligations" => McpSpecificationObligations.Read(snapshot, arguments),
            "slice-readiness" => _workspaces.SliceReadiness(root, documents, snapshot, arguments),
            "find-assertion-gaps" => McpFixtureQueries.AssertionGaps(
                snapshot,
                McpJson.Integer(arguments, "offset", 0, 0, int.MaxValue),
                McpJson.Integer(arguments, "limit", 50, 1, 200),
                McpJson.OptionalString(arguments, "scope"),
                McpJson.OptionalString(arguments, "document")),
            _ => McpModelQueries.Describe(snapshot, documents.Length, arguments)
        };
        var result = McpJson.ToolResult(value);
        _workspaces.RefusePendingWorkspace();
        return result;
    }
}
