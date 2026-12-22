// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceAuthoring;

public class when_editing_and_moving_with_mapped_authorization
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_keep_mappings_during_unrelated_edits_and_moves(bool repeated)
    {
        const string Description = "An office was recorded";
        var source = """
            policy InRegion
              region String
              require authenticated
            module Directory
              feature Offices
                slice StateChange UpdateOffice
                  command UpdateOffice
                    homeRegion String
                    workRegion String
                    authorize InRegion
                      region = homeRegion
            """ + (repeated ? "\n        authorize InRegion\n          region = workRegion" : "") + "\n" + """
                  event OfficeRecorded
                    label String
                slice StateChange CatalogOffice
                  event OfficeCataloged
            """;
        var application = ApplicationIdentity.Create("Directory");
        var document = WorkspaceDocument.Create("directory", PortablePlayPath.Parse("directory.play"), Encoding.UTF8.GetBytes(source));
        var workspace = ScreenplayWorkspace.Create("Directory", [document], SemanticIdentityCatalog.Empty(application));
        var entry = WorkspaceSyntaxIndex.Create(workspace).Entries.Single(candidate => candidate.Node is EventSyntax { Name: "OfficeRecorded" });
        var recorded = (EventSyntax)entry.Node;

        var edited = workspace.ProposeAuthoring(new()
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Formatting = WorkspaceAuthoringFormatting.CanonicalizeTouchedDocuments,
            Validation = WorkspaceAuthoringValidation.Authoring,
            Operations = [new ReplaceWorkspaceNode(entry.Handle, recorded, recorded with { Description = Description })]
        });
        var sourceSlice = SemanticAddress.ForSlice(application, "Directory", "Offices", "UpdateOffice");
        var destinationSlice = SemanticAddress.ForSlice(application, "Directory", "Offices", "CatalogOffice");
        var moved = workspace.ProposeMove(new()
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Formatting = WorkspaceAuthoringFormatting.CanonicalizeTouchedDocuments,
            Target = SemanticAddress.ForEventContract(sourceSlice, "OfficeRecorded"),
            NewParent = destinationSlice
        });

        Assert.True(edited.Accepted, string.Join(" | ", edited.Conflicts.Select(conflict => conflict.Message)));
        Assert.True(moved.Accepted, string.Join(" | ", moved.Conflicts.Select(conflict => conflict.Message)));
        var editedEntries = WorkspaceSyntaxIndex.Create(edited.Workspace!).Entries;
        var movedEntries = WorkspaceSyntaxIndex.Create(moved.Workspace!).Entries;
        editedEntries.Select(item => item.Node).OfType<EventSyntax>().Single(item => item.Name == "OfficeRecorded").Description.ShouldEqual(Description);
        movedEntries.Select(item => item.Address).ShouldContain(SemanticAddress.ForEventContract(destinationSlice, "OfficeRecorded"));
        foreach (var entries in new[] { editedEntries, movedEntries })
        {
            var gate = entries.Select(item => item.Node).OfType<AuthorizeSyntax>().Single();
            if (repeated) gate.References().Select(reference => reference.Mappings!.Single().Property).ShouldEqual(["homeRegion", "workRegion"]);
            else gate.Mappings!.Select(mapping => mapping.Property).ShouldEqual(["homeRegion"]);
        }
    }
}
