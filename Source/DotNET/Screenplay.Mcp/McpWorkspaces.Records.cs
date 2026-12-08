// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Cratis.Screenplay.Scaffolding;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp;

internal sealed partial class McpWorkspaces
{
    internal object ProposeRecords(JsonElement arguments)
    {
        var workspace = Current();
        var authoring = new WorkspaceAuthoringRequest
        {
            ExpectedRevision = WorkspaceRevision.Parse(McpJson.RequiredString(arguments, "expectedRevision")),
            ExpectedCatalogRevision = CatalogRevision.Parse(McpJson.RequiredString(arguments, "expectedCatalogRevision")),
            Formatting = WorkspaceAuthoringFormatting.PreserveExactSource,
            Validation = WorkspaceAuthoringValidation.Authoring,
            AttachmentLoader = documents => McpAttachmentContents.Load(Root, documents, AttachmentRequest)
        };
        if (authoring.ExpectedRevision != workspace.Revision || authoring.ExpectedCatalogRevision != workspace.IdentityCatalog.Revision)
        {
            return Rejected(workspace.ProposeAuthoring(authoring));
        }

        RefusePendingWorkspace();
        Root.Verify(workspace);
        if (!ReadRecordRequest(arguments, out var request, out var error))
        {
            return ScaffoldRefusal("InvalidRequest", error);
        }

        var hasModel = workspace.Documents.Length > 0;
        if (!ScaffoldPath(McpJson.OptionalString(arguments, "into"), request.Plural, hasModel, out var path, out error))
        {
            return ScaffoldRefusal("InvalidRequest", error);
        }

        RecordScaffoldFacts facts;
        try
        {
            facts = hasModel ? RecordScaffoldFacts.Read(workspace.Documents) : RecordScaffoldFacts.Empty;
        }
        catch (RecordScaffoldRefused refusal)
        {
            return ScaffoldRefusal("ModelDoesNotCompile", refusal.Message);
        }

        var problems = RecordScaffold.Check(request, facts);
        if (problems.Count > 0)
        {
            return ScaffoldRefusal("ScaffoldRefused", string.Join(' ', problems));
        }

        var scaffold = RecordScaffold.Build(request, facts, newRoot: !hasModel);
        var document = ScaffoldDocument(workspace, path, scaffold.Source);
        return ProposeSourceDocuments(workspace, authoring, [document], arguments, candidate => RefuseIntroducedScaffoldErrors(workspace, candidate));
    }

    static bool ReadRecordRequest(JsonElement arguments, out RecordScaffoldRequest request, out string error) => RecordScaffoldRequest.TryCreate(
        McpJson.RequiredString(arguments, "name"),
        RecordStrings(arguments, "properties"),
        RecordStrings(arguments, "references"),
        RecordStrings(arguments, "search"),
        RecordStrings(arguments, "slices"),
        McpJson.OptionalString(arguments, "module"),
        McpJson.OptionalString(arguments, "feature"),
        McpJson.OptionalString(arguments, "plural"),
        out request,
        out error);

    static string[] RecordStrings(JsonElement arguments, string name) =>
        [.. McpAstOperations.Values(arguments, name).Select(item => item.ValueKind == JsonValueKind.String
            ? item.GetString()!
            : throw new McpFailure($"'{name}' must contain only strings.", -32602))];

    static bool ScaffoldPath(string? into, string plural, bool hasModel, [NotNullWhen(true)] out PortablePlayPath? path, out string error)
    {
        path = null;
        if (!RecordScaffold.TargetPath(into, plural, hasModel, out var target, out error))
        {
            return false;
        }

        if (PortablePlayPath.TryParse(target, out path)) return true;
        error = $"--into '{target}' must be a .play file inside the model folder.";
        return false;
    }

    static WorkspaceOperation ScaffoldDocument(ScreenplayWorkspace workspace, PortablePlayPath path, string source)
    {
        var existing = workspace.Documents.FirstOrDefault(document => document.Path == path);
        return existing is null
            ? new AddWorkspaceDocument { StableKey = Path.GetFileNameWithoutExtension(path.Value), Path = path, Bytes = [.. Encoding.UTF8.GetBytes(source)] }
            : new ReplaceWorkspaceDocument { Document = existing.Id, Bytes = [.. Encoding.UTF8.GetBytes(RecordScaffold.Append(existing.Text, source))] };
    }

    static object? RefuseIntroducedScaffoldErrors(ScreenplayWorkspace before, ScreenplayWorkspace candidate)
    {
        var errors = McpIntroducedErrors.Between(before, candidate);
        return errors.Count == 0
            ? null
            : ScaffoldRefusal("ScaffoldIntroducesErrors", $"The scaffold introduces errors: {string.Join("; ", errors.Select(error => JsonSerializer.Serialize(error, McpJson.Options)))}");
    }

    static object ScaffoldRefusal(string failureKind, string message) => McpJson.ToolResult(new { success = false, failureKind, message }, true);
}
