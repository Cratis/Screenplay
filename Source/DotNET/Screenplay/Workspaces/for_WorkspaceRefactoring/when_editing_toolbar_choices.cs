// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Indexing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

[PerFactSpecificationLifecycle]
public class when_editing_toolbar_choices : given.a_refactoring_workspace
{
    const string Choice = "choose itemId from query PickerRows show name";
    const string Parameter = "parameter itemId from item.rowId";

    [Theory]
    [InlineData("PickerRows", "Candidates", "query")]
    [InlineData("name", "caption", "show")]
    [InlineData("related", "selectedIds", "choose")]
    void should_rewrite_choices_in_both_invokers(string original, string replacement, string clause)
    {
        // Form choices keep their existing rename restrictions; exercise the new hosts independently.
        Open(Source().Replace("  form RetryForm for Retry\n    field itemId\n      choose from query FormRows show name\n", string.Empty, StringComparison.Ordinal)
            .Replace("          item useRow action Retry for item", "          item useRow action Retry for item\n            choose related from query PickerRows show rowId", StringComparison.Ordinal));
        var result = clause == "query"
            ? Workspace.ProposeRename(Rename<QuerySyntax>(original, replacement))
            : Workspace.ProposeProperty(new()
            {
                ExpectedRevision = Workspace.Revision,
                ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
                Target = WorkspaceSyntaxIndex.Create(Workspace).Entries.Single(entry => entry.Node is PropertySyntax property && property.Name == original).Handle,
                ExpectedName = original,
                Action = "rename",
                NewName = replacement
            });
        Assert.True(result.Accepted, string.Join("; ", result.Conflicts.Select(conflict => conflict.Message)));
        var choices = result.Workspace!.Documents.Single().Text.Split('\n').Where(line => line.TrimStart().StartsWith("choose ", StringComparison.Ordinal)).ToArray();
        Assert.Equal(clause == "query" ? 4 : 2, choices.Count(line => line.Contains($"{clause} {replacement}", StringComparison.Ordinal)));
        Assert.DoesNotContain(choices, line => line.Contains($"{clause} {original}", StringComparison.Ordinal));
    }

    [Fact]
    void should_resolve_the_choice_query_input_and_display_in_the_dependency_index()
    {
        Open(Source());
        var index = new AuthoringSnapshot(Workspace.Documents).Index;
        var query = index.Declarations.Single(declaration => declaration.Syntax is QuerySyntax && declaration.Name == "PickerRows");
        Assert.Equal(3, index.Incoming(query).Count(reference => reference.Reference.Role == "pickerQuery"));

        var links = index.PropertyLinks.Links.Where(link => link.Reference.Role == "choice-input" || link.Reference.Role == "choice-display").ToArray();
        Assert.Equal(6, links.Length);
        Assert.All(links, link =>
        {
            var target = Assert.Single(link.Candidates);
            Assert.IsType<PropertySyntax>(target.Syntax);
            Assert.Equal(link.Reference.Name, target.Name);
            Assert.Equal(link.Reference.Role == "choice-input" ? "Retry" : "Row", target.Scope[^1]);
        });
    }

    [Fact]
    void should_offer_two_independent_repairs_for_the_conflicting_item()
    {
        Open(Source().Replace(Choice, $"{Choice}\n            {Parameter}", StringComparison.Ordinal));
        var index = WorkspaceSyntaxIndex.Create(Workspace);
        var diagnostic = Assert.Single(index.RepairableDiagnostics, diagnostic => diagnostic.Code == DiagnosticCodes.ConflictingInputChoice);
        var repairs = WorkspaceDiagnosticRepairs.Find(index, Workspace.Revision, diagnostic);
        Assert.Equal(2, repairs.Length);
        var retained = repairs.Select(repair =>
        {
            var result = WorkspaceDiagnosticRepairs.ProposeRepair(Workspace, repair.DiagnosticCode, repair.Subject, new()
            {
                ExpectedRevision = Workspace.Revision,
                ExpectedCatalogRevision = Workspace.IdentityCatalog.Revision,
                Validation = WorkspaceAuthoringValidation.Authoring,
                Formatting = repair.RequiredFormatting
            });
            Assert.True(result.Accepted);
            var repaired = WorkspaceSyntaxIndex.Create(result.Workspace!).Entries.Select(entry => entry.Node).OfType<ToolbarItemSyntax>().Single(item => item.Name == "retry");
            return (repaired.Choices.Any(choice => choice.Property == "itemId"), repaired.Parameters.Any(parameter => parameter.Name == "itemId"));
        });
        Assert.Equal(new[] { (false, true), (true, false) }, retained.OrderBy(value => value.Item1));
    }

    static string Source([CallerFilePath] string path = "") => File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "../../../../Screenplay/Compiler/Conformance/property-choices.play"));

    void Open(string source) => Workspace = ScreenplayWorkspace.Create("Work", [Document("work", "work.play", source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Work")));
}
