// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Parsing.for_InteractionParser;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Semantics.Execution.for_SemanticQueryRun;
using Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;
using Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring.given;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRenameOccurrences;

public class when_listing_rename_occurrences
{
    const string Orders = """
        module Orders
          feature Placing
            slice StateChange Write
              command Place
                produces Placed
              event Placed
              specification Placement
                when Place
                then Placed
            slice StateView Browse
              readmodel Order
                title String
              query ListOrders => Order[]
                filter term String optional matching title contains term
                tone status
                  danger "Urgent" when title == "urgent"
              screen OrdersScreen
                action Orders.Placing.Write.Place
                data Order[] via query ListOrders
                table Order
                  column status
        """;

    [Theory]
    [InlineData("CommandSyntax", "Place", "Submit", false)]
    [InlineData("EventSyntax", "Placed", "Submitted", false)]
    [InlineData("EventSyntax", "Placed", "Submitted", true)]
    [InlineData("ModuleSyntax", "Orders", "Sales", false)]
    [InlineData("SliceSyntax", "Write", "Create", false)]
    [InlineData("QueryParameterSyntax", "term", "search", false)]
    [InlineData("CommandSyntax", "Déposer", "Submit", false)]
    [InlineData("QueryToneSyntax", "status", "state", false)]
    public void should_report_the_exact_patches_a_rename_makes(string kind, string name, string replacement, bool pinned)
    {
        var source = pinned ? Orders.Replace("event Placed", "event Placed\n        id \"originalPlaced\"", StringComparison.Ordinal) : Orders;
        if (name == "Déposer")
        {
            source = source.Replace("command Place", "command Déposer", StringComparison.Ordinal)
                .Replace("when Place", "when Déposer", StringComparison.Ordinal).Replace(".Write.Place", ".Write.Déposer", StringComparison.Ordinal);
        }

        AssertExactPatches(Workspace(source), kind, name, replacement, removePin: kind == "EventSyntax" && !pinned);
    }

    [Theory]
    [InlineData("EventStreamSyntax", "Ledger", "History")]
    [InlineData("EventStreamIdPartSyntax", "period", "month")]
    [InlineData("ScreenSyntax", "InvoiceDetails", "Details")]
    [InlineData("SinkSyntax", "Reporting", "Analytics")]
    [InlineData("ReadModelSyntax", "Order", "Purchase")]
    [InlineData("PropertySyntax", "label", "title")]
    [InlineData("PropertySyntax", "part", "segment")]
    [InlineData("SpecificationParameterSyntax", "amount", "value")]
    [InlineData("SpecificationCaseSyntax", "Small", "Tiny")]
    [InlineData("ModuleSyntax", "A", "B")]
    [InlineData("ModuleSyntax", "M", "N")]
    [InlineData("ProvideSyntax", "viewer", "reader")]
    public void should_match_rename_across_structured_and_repeated_sites(string kind, string name, string replacement)
    {
        var workspace = name switch
        {
            "M" => when_renaming_imported_hierarchies.Workspace("native"),
            "A" => Workspace("module Consumer\n  depends on A // first\n  depends on A // second\nmodule A\n"),
            "Ledger" or "period" => Workspace(when_renaming_stream_id_parts.Source.Replace("period = period", "period    =    period", StringComparison.Ordinal)),
            "InvoiceDetails" => Workspace(when_opening_a_screen_as_a_dialog.Document),
            "Order" => Workspace(Orders[..Orders.IndexOf("      screen OrdersScreen", StringComparison.Ordinal)].TrimEnd()),
            "Reporting" => Workspace(when_renaming_a_sink.Source),
            "label" => Workspace(when_filtering_by_child_collection_membership.Source.Replace("FILTER", "matching labels.label contains label", StringComparison.Ordinal)),
            "part" => Workspace(a_workspace_with_an_absent_read_model_key.Source),
            "viewer" => Workspace("""
                availability Readiness
                  when $context.viewer.title == "urgent"
                provide viewer Order optional from query OrderById by $context.arguments.id
                module Orders
                  feature Browse
                    slice StateView Lookup
                      query OrderById => Order optional
                        by id String
                      readmodel Order
                        id String
                        title String
                """),
            _ => Workspace(when_renaming_specification_cases.Source)
        };
        AssertExactPatches(workspace, kind, name, replacement);
    }

    [Theory]
    [InlineData("$context.viewer.count")]
    [InlineData("$context.viewer.count + 1")]
    public void should_report_only_the_provided_name_in_an_aligned_mapping(string expression)
    {
        var source = $"""
            provide viewer Order optional from query OrderById by $context.arguments.id
            module Orders
              feature Placing
                slice StateChange Write
                  command Place
                    produces Placed
                      count    =    {expression}
                  event Placed
                    count Int
                slice StateView Lookup
                  query OrderById => Order optional
                    by id String
                  readmodel Order
                    id String
                    count Int
            """;
        AssertExactPatches(Workspace(source), "ProvideSyntax", "viewer", "reader");
    }

    static void AssertExactPatches(ScreenplayWorkspace workspace, string kind, string name, string replacement, bool removePin = false)
    {
        var target = WorkspaceSyntaxIndex.Create(workspace).Entries.First(entry => entry.Kind == kind && entry.RenameName == name);
        var report = workspace.FindRenameOccurrences(new() { ExpectedRevision = workspace.Revision, Target = target.Handle });
        var rename = workspace.ProposeRename(new()
        {
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision,
            Target = target.Handle,
            ExpectedName = name,
            NewName = replacement
        });

        Assert.True(report.Rename.Available, report.Rename.Reason);
        Assert.True(rename.Accepted, string.Join("; ", rename.Conflicts.Select(conflict => conflict.Message)));
        Assert.Contains(report.Occurrences, occurrence => occurrence.Role == WorkspaceOccurrenceRole.Declaration);
        foreach (var document in workspace.Documents)
        {
            var lines = document.Text.Split('\n');
            foreach (var occurrence in report.Occurrences.Where(occurrence => occurrence.DocumentId == document.Id).OrderByDescending(occurrence => occurrence.Column))
            {
                var line = lines[occurrence.Line - 1];
                var start = occurrence.Column - 1;
                var span = line.Substring(start, occurrence.Length);
                Assert.Equal(name, span);
                lines[occurrence.Line - 1] = line[..start] + replacement + line[(start + span.Length)..];
            }

            var renamed = rename.Workspace!.Documents.Single(candidate => candidate.Id == document.Id).Text;
            if (removePin) renamed = renamed.Replace("\n        id \"Placed\"", string.Empty, StringComparison.Ordinal);
            Assert.Equal(Encoding.UTF8.GetBytes(renamed), Encoding.UTF8.GetBytes(string.Join('\n', lines)));
        }
    }

    [Fact]
    public void should_rename_a_command_reference_inside_a_scenario()
    {
        var workspace = Workspace(Orders.Replace("    slice StateChange Write", "    scenario Ordering\n      step Start\n        when Place\n    slice StateChange Write", StringComparison.Ordinal));
        var target = WorkspaceSyntaxIndex.Create(workspace).Entries.Single(entry => entry.Kind == "CommandSyntax" && entry.RenameName == "Place");
        var report = workspace.FindRenameOccurrences(new() { ExpectedRevision = workspace.Revision, Target = target.Handle });
        Assert.Contains(report.Occurrences, occurrence => occurrence.Line == 5);
        AssertExactPatches(workspace, "CommandSyntax", "Place", "Submit");
    }

    [Theory]
    [InlineData("Orders", "Orders")]
    [InlineData("Place", "Place")]
    [InlineData("action", null)]
    [InlineData(" ", null)]
    public void should_resolve_the_segment_under_the_cursor(string token, string? name)
    {
        var workspace = Workspace(Orders);
        var document = workspace.Documents.Single();
        var lines = document.Text.Split('\n');
        var line = Array.FindIndex(lines, line => line.Contains("action Orders", StringComparison.Ordinal));
        var column = lines[line].LastIndexOf(token, StringComparison.Ordinal) + 1;
        var report = workspace.FindRenameOccurrences(new() { ExpectedRevision = workspace.Revision, Path = document.Path, Line = line + 1, Column = column });
        Assert.Equal(name, report.Target?.Name);
        Assert.Equal(name is not null, report.Rename.Available);
    }

    internal static ScreenplayWorkspace Workspace(params string[] sources) => ScreenplayWorkspace.Create("Orders",
        [.. sources.Select((source, index) => WorkspaceDocument.Create($"orders-{index}", PortablePlayPath.Parse($"orders-{index}.play"), Encoding.UTF8.GetBytes(source)))],
        SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Orders")));
}
