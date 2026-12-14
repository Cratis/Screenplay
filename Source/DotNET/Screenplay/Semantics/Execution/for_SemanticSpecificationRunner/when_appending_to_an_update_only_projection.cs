// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner;

public class when_appending_to_an_update_only_projection
{
    [Fact]
    void should_pass_an_absence_assertion_when_the_only_from_handler_cannot_create()
    {
        const string source = """
            module Billing
              feature Receivables
                slice StateChange Payments
                  command RecordPayment
                    paymentId String identifier
                    invoiceId String
                    paid Decimal
                    produces PaymentRecorded
                      for paymentId
                      invoiceId = invoiceId
                      paid = paid
                  event PaymentRecorded
                    invoiceId String
                    paid Decimal
                slice StateView Balances
                  readmodel Balance
                    invoiceId String key
                    paid Decimal
                  projection Balances => Balance
                    from PaymentRecorded key invoiceId update only
                      paid = paid
                  specification UnknownInvoice
                    when append PaymentRecorded
                      for "payment-17"
                      invoiceId = "invoice-42"
                      paid = 12
                    then no readmodel Balance for "invoice-42"
            """;
        const string key = "update-only-projection";
        var catalog = SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing"));
        var document = SemanticSourceDocument.Create(catalog.ResolveDocument(key), key, "billing.play", source);
        var compilation = new SemanticModelCompiler().Compile("Billing", SemanticDocumentSet.Create([document], catalog));
        Assert.True(compilation.Success, string.Join('\n', compilation.Diagnostics.Select(diagnostic => diagnostic.Message)));
        var plan = compilation.Value!;
        var specification = plan.Model.Application.Modules.Single().Features.Single().Slices.SelectMany(slice => slice.Specifications).Single();
        var run = new SemanticSpecificationRunner().Run(plan, specification.Id);
        run.Passed.ShouldBeTrue();
        run.Execution.World.ReadModels.ShouldBeEmpty();
    }
}
