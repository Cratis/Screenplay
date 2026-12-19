// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner;

public class when_omitting_optional_specification_properties : a_semantic_binder
{
    const string Source =
        """
        module Invoicing
          feature Invoices
            slice StateChange RegisteringInvoices
              command RegisterInvoice
                invoiceNumber String
                note String optional
                produces when invoiceNumber != "reserved"
                  InvoiceRegistered
                    for invoiceNumber
                    invoiceNumber = invoiceNumber
                    note = note
              event InvoiceRegistered
                invoiceNumber String
                note String optional
              readmodel InvoiceSummary
                invoiceNumber String
                note String optional
              query InvoiceByNumber => InvoiceSummary?
                by invoiceNumber String
              projection InvoiceSummaryProjection => InvoiceSummary
                from InvoiceRegistered key invoiceNumber
                  note = note
              specification AppendingInvoices
                given InvoiceRegistered invoiceNumber = "INV-1"
                when append InvoiceRegistered invoiceNumber = "INV-2"
                then readmodel InvoiceSummary
                  invoiceNumber = "INV-1"
                  note = null
                then readmodel InvoiceSummary
                  invoiceNumber = "INV-2"
                  note = null
              specification SkippingAReservedNumber
                given readmodel InvoiceSummary
                  invoiceNumber = "INV-1"
                when RegisterInvoice invoiceNumber = "reserved"
                then no events
                then readmodel InvoiceSummary
                  invoiceNumber = "INV-1"
        """;

    [Theory]
    [InlineData("AppendingInvoices")]
    [InlineData("SkippingAReservedNumber")]
    void should_bind_and_run_without_supplying_optional_values(string name)
    {
        var bound = Bind(Source);
        bound.Diagnostics.ShouldBeEmpty();
        var compilation = bound.Value!;
        var plan = SemanticExecutionPlan.Compile(compilation.Model).Plan!;
        var specification = plan.Specifications.Values.Single(specification => specification.Name == name);
        var result = new SemanticSpecificationRunner().Run(compilation, specification.Id);
        result.Failures.ShouldBeEmpty();
        result.Passed.ShouldBeTrue();
    }
}
