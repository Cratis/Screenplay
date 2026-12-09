// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.for_ScreenplayCompiler.given;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_projection_blocks;

// The InvoiceDetails projection of the invoicing sample, bound verbatim against declarations for everything it names. Every block
// it uses - key, every/exclude children, multi-mapping from, join, children with parent keys, add/count, nested, clear with,
// remove with, remove via join, $causedBy.<member>, and text templates - is admitted.
public class the_invoicing_invoice_details_projection : for_SemanticModelBinder.given.a_semantic_binder
{
    const string Declarations =
        """
        concept InvoiceId : Uuid
        concept CustomerId : Uuid
        type InvoiceItem
          lineNumber Int
          quantity Int
          unitPrice Decimal
          subtotal Decimal?
          itemCount Int?
        type Shipment
          carrier String
        module Invoicing
          feature Invoices
            slice StateChange Events
              event InvoiceRegistered
                invoiceId InvoiceId
                customerId CustomerId
                invoiceNumber String
                currency String
                paymentTerms Int
                dueDate Date
              event InvoiceSent
                sentAt DateTime
              event InvoicePaid
                paidAt DateTime
              event InvoiceMarkedOverdue
                overdueAt DateTime
              event CustomerRegistered
                name String
              event InvoiceLineItemAdded
                invoiceId InvoiceId
                lineNumber Int
                quantity Int
                unitPrice Decimal
              event InvoiceLineItemRemoved
                invoiceId InvoiceId
                lineNumber Int
              event InvoiceShipped
                carrier String
              event InvoiceShippingCleared
                invoiceId InvoiceId
              event CustomerAccountClosed
                customerId CustomerId
            slice StateView InvoiceDetails
              readmodel InvoiceDetailsReadModel
                invoiceId InvoiceId
                customerId CustomerId
                invoiceNumber String
                currency String
                paymentTerms Int
                status String
                dueDate Date
                registeredAt DateTime?
                registeredBy String?
                registeredByUser String?
                registeredForSubject String?
                displayLabel String?
                sentAt DateTime?
                paidAt DateTime?
                overdueAt DateTime?
                customerName String?
                lineItems InvoiceItem[]
                shipping Shipment?
                lastUpdatedAt DateTime?
              query GetInvoice => InvoiceDetailsReadModel?
                by invoiceId InvoiceId

        """;

    CompilationResult<SemanticCompilation> _result;
    string _projection;

    void Establish()
    {
        var lines = Samples.Invoicing.Split('\n');
        var start = Array.FindIndex(lines, _ => _.TrimStart().StartsWith("projection InvoiceDetails =>", StringComparison.Ordinal));
        var end = Array.FindIndex(lines, start + 1, _ => _.TrimStart().StartsWith("screen ", StringComparison.Ordinal));
        _projection = string.Join('\n', lines[start..end]).TrimEnd();
    }

    void Because() => _result = Bind(Declarations + _projection + "\n");

    [Fact] void should_bind_the_template_mapping() => _result.Success.ShouldBeTrue();
    [Fact] void should_select_the_template_semantic_version() => _result.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V68);
    [Fact] void should_bind_one_transition_per_from_event() => Scope.From.Length.ShouldEqual(4);
    [Fact] void should_bind_the_join() => Scope.Joins.Length.ShouldEqual(1);
    [Fact] void should_bind_the_children() => Scope.Children.Single().Scope.Removals.Length.ShouldEqual(1);
    [Fact] void should_bind_the_nested_object() => Scope.Nested.Single().Scope.Removals.Length.ShouldEqual(1);
    [Fact] void should_bind_the_join_removal() => Scope.JoinRemovals.Length.ShouldEqual(1);
    [Fact] void should_exclude_children_from_every() => Scope.Every!.IncludeChildren.ShouldBeFalse();

    SemanticProjectionScope Scope => _result.Value!.Model.Application.Modules.Single().Features.Single().Slices.SelectMany(_ => _.Projections).Single().Scope!;

}
