// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing.for_InteractionParser;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces.for_WorkspaceRefactoring;

public class when_renaming_a_screen_opened_as_a_dialog : given.a_refactoring_workspace
{
    [Theory]
    [InlineData("")]
    [InlineData("Billing.Invoices.Browse.")]
    void should_rename_the_declaration_and_both_openers(string qualification)
    {
        var source = when_opening_a_screen_as_a_dialog.Document.Replace("dialog screen InvoiceDetails", $"dialog screen {qualification}InvoiceDetails", StringComparison.Ordinal);
        var result = ProposeRename(source);

        result.Accepted.ShouldBeTrue();
        var nodes = WorkspaceSyntaxIndex.Create(result.Workspace!).Entries.Select(entry => entry.Node).ToArray();
        nodes.OfType<ScreenSyntax>().Select(screen => screen.Name).ShouldContain("Details");
        (nodes.OfType<OpenScreenDialogActionSyntax>().Single().Screen, nodes.OfType<ToolbarItemSyntax>().Single().Target).ShouldEqual(($"{qualification}Details", $"{qualification}Details"));
    }

    [Fact]
    void should_keep_a_free_dialog_screen_adopted()
    {
        var source = "screen InvoiceDetails\n  fits dialog\n" + when_opening_a_screen_as_a_dialog.Document
            .Split("      screen InvoiceDetails", StringSplitOptions.None)[0]
            .Replace("      screen InvoiceList", "      uses screen InvoiceDetails\n      screen InvoiceList", StringComparison.Ordinal)
            .Replace("            parameter invoiceId from item.invoiceId\n", string.Empty, StringComparison.Ordinal)
            .Replace("            with invoiceId from item.invoiceId\n", string.Empty, StringComparison.Ordinal);
        var result = ProposeRename(source);

        result.Accepted.ShouldBeTrue();
        var nodes = WorkspaceSyntaxIndex.Create(result.Workspace!).Entries.Select(entry => entry.Node);
        nodes.OfType<UsesScreenSyntax>().Single().Screen.ShouldEqual("Details");
    }

    [Fact]
    void should_preserve_the_navigation_target_refusal_when_a_dialog_also_selects_the_screen()
    {
        var source = for_ScreenplayCompiler.when_compiling_a_navigation_screen_target.Layout + when_opening_a_screen_as_a_dialog.Document
            .Replace("module Billing\n", "module Billing\n  outlet sidebar extends\n    item invoices title \"Invoice\" target Billing.Invoices screen InvoiceDetails\n", StringComparison.Ordinal)
            .Replace("fits dialog", "fits dialog, page", StringComparison.Ordinal);

        new ScreenplayCompiler().Compile(source).Success.ShouldBeTrue();
        var result = ProposeRename(source);
        result.Accepted.ShouldBeFalse();
        result.Conflicts.Single().Kind.ShouldEqual(WorkspaceConflictKind.InvalidOperation);
    }

    [Fact]
    void should_refuse_when_toolbar_navigation_also_selects_the_dialog_screen()
    {
        var source = when_opening_a_screen_as_a_dialog.Document
            .Replace("          item details dialog screen InvoiceDetails", "          item page navigate to InvoiceDetails\n          item details dialog screen InvoiceDetails", StringComparison.Ordinal)
            .Replace("fits dialog", "fits dialog, page", StringComparison.Ordinal);

        new ScreenplayCompiler().Compile(source).Success.ShouldBeTrue();
        var result = ProposeRename(source);
        result.Accepted.ShouldBeFalse();
        result.Conflicts.Single().Kind.ShouldEqual(WorkspaceConflictKind.InvalidOperation);
    }

    static WorkspaceAuthoringResult ProposeRename(string source)
    {
        var workspace = ScreenplayWorkspace.Create("Billing", [Document("model", "application.play", source)], SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing")));
        var target = WorkspaceSyntaxIndex.Create(workspace).Entries.Single(entry => entry.Node is ScreenSyntax { Name: "InvoiceDetails" });
        return workspace.ProposeRename(new()
        {
            Target = target.Handle,
            ExpectedName = "InvoiceDetails",
            NewName = "Details",
            ExpectedRevision = workspace.Revision,
            ExpectedCatalogRevision = workspace.IdentityCatalog.Revision
        });
    }
}
