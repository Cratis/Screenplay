// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpWorkspaces
{
    internal object ReadOccurrences(JsonElement arguments)
    {
        var workspace = CheckedCurrent(arguments);
        var request = ReadOccurrenceSelection(workspace, arguments) with { ReleaseBaseline = _planningBaseline?.Read };
        var report = workspace.FindRenameOccurrences(request);
        return McpJson.ToolResult(new
        {
            workspace = McpWorkspaceTransport.Describe(workspace),
            target = report.Target is null ? null : DescribeOccurrenceTarget(report.Target),
            report.Rename,
            candidates = report.Candidates.Select(DescribeOccurrenceTarget),
            page = McpPaging.Page(report.Occurrences, DescribeOccurrence, arguments, workspace.Revision.ToString())
        });
    }

    static object DescribeOccurrence(WorkspaceOccurrence occurrence) => new
    {
        documentId = occurrence.DocumentId.ToString(),
        path = occurrence.Path.Value,
        occurrence.Line,
        occurrence.Column,
        occurrence.Length,
        role = occurrence.Role.ToString()
    };

    static object DescribeOccurrenceTarget(WorkspaceOccurrenceTarget target) => new
    {
        handle = McpAstHandles.Describe(target.Handle),
        target.Name,
        target.Kind,
        address = target.Address is null ? null : McpSemanticAddresses.Describe(target.Address)
    };

    static WorkspaceOccurrenceRequest ReadOccurrenceSelection(ScreenplayWorkspace workspace, JsonElement arguments)
    {
        var path = McpJson.OptionalString(arguments, "path");
        var documentId = McpJson.OptionalString(arguments, "documentId");
        var line = McpJson.Integer(arguments, "line", 0, 1, int.MaxValue);
        var column = McpJson.Integer(arguments, "column", 0, 1, int.MaxValue);
        if (arguments.TryGetProperty("target", out var target))
        {
            if (path is not null || documentId is not null || line != 0 || column != 0)
                throw new McpFailure("Select either a declaration handle or a source position.", -32602);
            return new() { ExpectedRevision = workspace.Revision, Target = McpAstHandles.Read(target) };
        }

        if ((path is null) == (documentId is null) || line == 0 || column == 0)
            throw new McpFailure("A position requires exactly one of path or documentId and both line and column.", -32602);
        var documentPath = path is not null ? PortablePlayPath.Parse(path) : workspace.Documents
            .FirstOrDefault(document => document.Id.ToString() == documentId)?.Path ?? throw new McpFailure("No current document matches documentId.", -32602);
        return new() { ExpectedRevision = workspace.Revision, Path = documentPath, Line = line, Column = column };
    }
}
