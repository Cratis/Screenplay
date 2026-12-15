// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Parsing.for_InteractionParser;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_opening_a_screen_as_a_dialog_with_a_wrong_target
{
    const string CompositeProvision = """
        shape Book
          title String

        screen BookPage
          title "Book"
          data Book
          summary Book
            field title label "Title"

        module Lending
          feature Catalog
            slice StateView Books
              readmodel CatalogEntry
                isbn Uuid key
                edition Int key
                title String
              query FindBook => CatalogEntry optional
                by
                  isbn Uuid
                  edition Int
              uses screen BookPage
                data Book via query FindBook by isbn
              screen Browse
                title "Browse"
        """;

    [Theory]
    [InlineData("    toolbar row\n      item details dialog screen BookPage\n        parameter isbn from item.isbn")]
    [InlineData("    on click\n      open dialog screen BookPage\n        with isbn from item.isbn")]
    void should_refuse_a_composite_query_key_provision_at_the_opener(string opener)
    {
        var source = CompositeProvision + "\n" + string.Join('\n', opener.Split('\n').Select(part => "    " + part));
        new ScreenplayCompiler().Compile(source).Diagnostics
            .Where(diagnostic => diagnostic.Code == DiagnosticCodes.IncompleteReadModelKey)
            .Select(diagnostic => diagnostic.Location.Line).ShouldContainOnly(CompositeProvision.Count(character => character == '\n') + 3);
    }

    [Fact]
    void should_leave_existing_adoption_unchanged() => new ScreenplayCompiler().Compile(CompositeProvision).Diagnostics
        .Where(diagnostic => diagnostic.Code == DiagnosticCodes.IncompleteReadModelKey).ShouldBeEmpty();

    [Theory]
    [InlineData("GetAlternateInvoice", 2)]
    [InlineData("Billing.Invoices.Browse.GetInvoice", 0)]
    void should_require_each_dialog_key_to_identify_one_query_argument(string secondQuery, int expectedErrors)
    {
        var source = when_opening_a_screen_as_a_dialog.Document
            .Replace("      screen InvoiceList", "      query GetAlternateInvoice => Invoice optional\n        by invoiceId Uuid\n      screen InvoiceList", StringComparison.Ordinal) +
            $"\n        data Invoice via query {secondQuery} by invoiceId";

        var result = new ScreenplayCompiler().Compile(source);
        result.Success.ShouldEqual(expectedErrors == 0);
        result.Diagnostics.Count(diagnostic => diagnostic.Code == DiagnosticCodes.UnknownDialogScreenParameter && diagnostic.Severity == DiagnosticSeverity.Error)
            .ShouldEqual(expectedErrors);
    }

    [Theory]
    [InlineData("InvoiceDetails\n        title", "NoLongerHere\n        title", "PLAY1242", DiagnosticSeverity.Warning)]
    [InlineData("fits dialog", "fits page", "PLAY1243", DiagnosticSeverity.Error)]
    [InlineData("invoiceId from item.invoiceId", "number from item.number", "PLAY1244", DiagnosticSeverity.Error)]
    [InlineData("parameter invoiceId from item.invoiceId", "parameter invoiceId from item.invoiceId\n            parameter invoiceId from item.invoiceId", "PLAY1244", DiagnosticSeverity.Error)]
    [InlineData("invoiceId from item.invoiceId", "number from item.number", "PLAY1245", DiagnosticSeverity.Error)]
    void should_report_invalid_dialog_opening(string original, string replacement, string code, DiagnosticSeverity severity) =>
        new ScreenplayCompiler().Compile(when_opening_a_screen_as_a_dialog.Document.Replace(original, replacement, StringComparison.Ordinal))
            .Diagnostics.ShouldContain(diagnostic => diagnostic.Code == code && diagnostic.Severity == severity);

    [Theory]
    [InlineData("fits dialog")]
    [InlineData("")]
    void should_accept_a_dialog_with_its_key_bound(string fits)
    {
        string[] codes = [DiagnosticCodes.UnknownDialogScreen, DiagnosticCodes.DialogScreenNotFitted, DiagnosticCodes.UnknownDialogScreenParameter,
            DiagnosticCodes.MissingDialogScreenParameter, DiagnosticCodes.DialogScreenReturnsPayload];
        new ScreenplayCompiler().Compile(when_opening_a_screen_as_a_dialog.Document.Replace("fits dialog", fits, StringComparison.Ordinal))
            .Diagnostics.Where(diagnostic => codes.Contains(diagnostic.Code, StringComparer.Ordinal)).ShouldBeEmpty();
    }
}
