// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.given;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_InteractionParser;

public class when_opening_a_screen_as_a_dialog
{
    internal const string Document = """
        module Billing
          feature Invoices
            slice StateView Browse
              readmodel Invoice
                invoiceId Uuid key
                number String
              query GetInvoice => Invoice optional
                by invoiceId Uuid
              screen InvoiceList
                title "Invoices"
                toolbar invoiceActions
                  item details dialog screen InvoiceDetails
                    parameter invoiceId from item.invoiceId
                on click
                  open dialog screen InvoiceDetails
                    with invoiceId from item.invoiceId
              screen InvoiceDetails
                title "Invoice"
                fits dialog
                data Invoice via query GetInvoice by invoiceId
        """;

    [Fact]
    void should_parse_an_interaction_with_open_time_arguments()
    {
        var tree = new ScreenplayCompiler().Parse(Document).Value!;
        var action = SyntaxNodes.Under(tree).OfType<OpenScreenDialogActionSyntax>().Single();
        (action.Screen, action.Arguments.Single().Name, action.Arguments.Single().Binding).ShouldEqual(("InvoiceDetails", "invoiceId", "item.invoiceId"));
    }

    [Theory]
    [InlineData("CommandDialog")]
    [InlineData("screen")]
    void should_keep_a_dialog_template(string template)
    {
        var tree = new ScreenplayCompiler().Parse(Document.Replace("open dialog screen InvoiceDetails", $"open dialog {template}", StringComparison.Ordinal)).Value!;
        SyntaxNodes.Under(tree).OfType<OpenDialogActionSyntax>().Single().DialogTemplate.ShouldEqual(template);
    }

    [Theory]
    [InlineData("result", "PLAY1246")]
    [InlineData("success", "PLAY0320")]
    [InlineData("failure", "PLAY0320")]
    void should_refuse_a_continuation(string keyword, string code)
    {
        var source = Document.Replace("with invoiceId from item.invoiceId", $"with invoiceId from item.invoiceId\n            on {keyword}\n              close dialog", StringComparison.Ordinal);
        new ScreenplayCompiler().Parse(source).Diagnostics.ShouldContain(diagnostic => diagnostic.Code == code && diagnostic.Severity == DiagnosticSeverity.Error);
    }
}
