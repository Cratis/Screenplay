// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Mcp.for_ModelNotes;

public class when_renaming_an_evidenced_command : given.an_evidence_workspace
{
    JsonElement _proposal;
    JsonElement _command;

    void Because()
    {
        var target = WorkspaceSyntaxIndex.Create(Original).Entries.Single(entry => entry.Address?.Kind == SemanticKind.Command);
        _proposal = Result(Workspaces.Rename(Arguments(new
        {
            expectedRevision = Original.Revision.ToString(),
            expectedCatalogRevision = Original.IdentityCatalog.Revision.ToString(),
            target = McpAstHandles.Describe(target.Handle),
            expectedName = "RegisterProject",
            newName = "StartProject"
        })));
        _ = Apply(_proposal);
        _ = Workspaces.Open(McpJson.Empty);
        var coverage = Result(Workspaces.ListNotes(Arguments(new { view = "evidence" })));
        _command = coverage.GetProperty("page").GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("address").GetProperty("kind").GetString() == "Command");
    }

    [Fact] void should_report_no_orphans() => _proposal.GetProperty("orphanedNotes").GetArrayLength().ShouldEqual(0);
    [Fact] void should_preserve_the_sidecar_bytes() => McpManagedFiles.Equal(Files.Read(ModelNotesStore.FileName), NotesBytes).ShouldBeTrue();

    [Fact]
    void should_keep_the_evidence_under_the_new_name()
    {
        var name = _command.GetProperty("address").GetProperty("parts").EnumerateArray().Last().GetProperty("key").GetString();
        var ids = _command.GetProperty("evidence").EnumerateArray().Select(reference => reference.GetProperty("id").GetString()).ToArray();
        (name, ids[0], ids[1], ids.Length).ShouldEqual(("StartProject", "E-012", "E-044", 2));
    }
}
