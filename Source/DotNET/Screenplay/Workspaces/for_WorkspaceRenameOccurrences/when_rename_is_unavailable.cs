// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.for_ScreenplayCompiler;
using Cratis.Screenplay.Parsing.for_InteractionParser;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRenameOccurrences;

public class when_rename_is_unavailable
{
    [Theory]
    [InlineData("SystemSyntax", "Remote")]
    [InlineData("AbilitySyntax", "Ping")]
    [InlineData("UniqueEventConstraintSyntax", "Once")]
    [InlineData("ScreenSyntax", "InvoiceDetails")]
    [InlineData("CommandSyntax", "Place")]
    public void should_return_the_same_reason_as_propose_rename(string kind, string name)
    {
        var workspace = kind switch
        {
            "SystemSyntax" or "AbilitySyntax" => when_listing_rename_occurrences.Workspace("system Remote\n  ability Ping safe\n"),
            "UniqueEventConstraintSyntax" => when_listing_rename_occurrences.Workspace("""
                module Orders
                  feature Placing
                    slice StateChange Write
                      event Placed
                      constraint Once
                        unique event Placed
                """),
            "ScreenSyntax" => when_listing_rename_occurrences.Workspace(when_compiling_a_navigation_screen_target.Layout + when_opening_a_screen_as_a_dialog.Document
                .Replace("module Billing\n", "module Billing\n  outlet sidebar extends\n    item invoices title \"Invoice\" target Billing.Invoices screen InvoiceDetails\n", StringComparison.Ordinal)
                .Replace("fits dialog", "fits dialog, page", StringComparison.Ordinal)),
            _ => when_listing_rename_occurrences.Workspace("module Orders\n  feature Placing\n    slice StateChange Write\n      command Place\n", "???\n")
        };
        var entry = WorkspaceSyntaxIndex.Create(workspace).Entries.Single(entry => entry.Kind == kind && entry.RenameName == name);
        var document = workspace.Documents.Single(document => document.Id == entry.Handle.Document);
        var lines = document.Text.Split('\n');
        var line = kind == "UniqueEventConstraintSyntax"
            ? Array.FindIndex(lines, line => line.TrimStart().StartsWith("constraint ", StringComparison.Ordinal))
            : entry.Location.Line - 1;
        var column = lines[line].LastIndexOf(name, StringComparison.Ordinal) + 1;
        var report = workspace.FindRenameOccurrences(new() { ExpectedRevision = workspace.Revision, Target = entry.Handle });
        var atDeclaration = workspace.FindRenameOccurrences(new() { ExpectedRevision = workspace.Revision, Path = document.Path, Line = line + 1, Column = column });
        var rename = workspace.ProposeRename(new()
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Target = entry.Handle,
            ExpectedName = name,
            NewName = "Renamed"
        });

        Assert.False(rename.Accepted);
        Assert.False(report.Rename.Available);
        Assert.Empty(report.Occurrences);
        Assert.Equal(Assert.Single(rename.Conflicts).Message, report.Rename.Reason);
        Assert.Equal(report.Rename, atDeclaration.Rename);
    }

    [Fact]
    public void should_return_candidates_at_an_ambiguous_reference()
    {
        const string source = """
            module Orders
              feature Retail
                slice StateChange Write
                  command Place
              feature Wholesale
                slice StateChange Write
                  command Place
              feature Checks
                slice StateChange Check
                  specification Placement
                    when Place
            """;
        var workspace = when_listing_rename_occurrences.Workspace(source);
        var document = Assert.Single(workspace.Documents);
        var lines = document.Text.Split('\n');
        var line = Array.FindIndex(lines, line => line.Contains("when Place", StringComparison.Ordinal));
        var report = workspace.FindRenameOccurrences(new()
        {
            ExpectedRevision = workspace.Revision,
            Path = document.Path,
            Line = line + 1,
            Column = lines[line].IndexOf("Place", StringComparison.Ordinal) + 1
        });

        Assert.False(report.Rename.Available);
        Assert.Null(report.Target);
        Assert.Empty(report.Occurrences);
        Assert.Equal(2, report.Candidates.Select(candidate => candidate.Handle).Distinct().Count());
        Assert.All(report.Candidates, candidate => Assert.Equal("Place", candidate.Name));
    }
}
