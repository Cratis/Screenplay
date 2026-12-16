// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.given;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_ScreenParser;

public class when_opening_a_screen_as_a_dialog
{
    [Theory]
    [InlineData("dialog screen InvoiceDetails", ToolbarItemKind.ScreenDialog, "InvoiceDetails")]
    [InlineData("dialog   screen  InvoiceDetails", ToolbarItemKind.ScreenDialog, "InvoiceDetails")]
    [InlineData("dialog CommandDialog", ToolbarItemKind.Dialog, "CommandDialog")]
    [InlineData("dialog screen", ToolbarItemKind.Dialog, "screen")]
    void should_retain_its_target_and_parameters(string target, ToolbarItemKind kind, string name)
    {
        var source = for_InteractionParser.when_opening_a_screen_as_a_dialog.Document.Replace("dialog screen InvoiceDetails", target, StringComparison.Ordinal);
        var tree = new ScreenplayCompiler().Parse(source).Value!;
        var item = SyntaxNodes.Under(tree).OfType<ToolbarItemSyntax>().Single();
        (item.Kind, item.Target, item.Parameters.Single().Name).ShouldEqual((kind, name, "invoiceId"));
    }
}
