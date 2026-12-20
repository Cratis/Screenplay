// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp.for_ModelNotes.given;

public class an_evidence_workspace : for_McpDurableState.given.a_durable_workspace
{
    internal McpWorkspaces Workspaces = null!;
    internal JsonElement Opened;
    internal ModelNotesDocument Notes = null!;
    internal byte[] NotesBytes = [];

    void Establish()
    {
        var command = Original.IdentityCatalog.Semantics.Single(assignment => assignment.Address.Kind == SemanticKind.Command);
        var note = new ModelNote(ModelNotesStore.NewId(), "evidence", "Observed POST /api/projects in evidence.json", new(command.Id.ToString()), ModelNotesAddress.From(command.Address), "author", DateTimeOffset.UtcNow, [new("E-012"), new("E-044")], null);
        Notes = new(Original.IdentityCatalog.Application.ToString(), [note]);
        NotesBytes = ModelNotesStore.Serialize(Notes);
        McpManagedFiles.WritePrivate(Files.PathFor(ModelNotesStore.FileName), NotesBytes);
        Workspaces = new(Root);
        Opened = Result(Workspaces.Open(McpJson.Empty));
    }

    internal static new JsonElement Arguments(object value) => JsonSerializer.SerializeToElement(value, McpJson.Options);

    internal JsonElement Apply(JsonElement proposal) => Result(Workspaces.Apply(Arguments(new
    {
        proposalId = proposal.GetProperty("proposalId").GetString(),
        expectedRevision = Opened.GetProperty("revision").GetString(),
        expectedCatalogRevision = Opened.GetProperty("catalogRevision").GetString()
    })));
}
