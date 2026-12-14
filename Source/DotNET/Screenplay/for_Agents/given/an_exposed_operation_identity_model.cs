// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.for_Agents.given;

public class an_exposed_operation_identity_model : a_manifest_model
{
    protected static string PerformedQueryModel => BindableModel.Replace(
        "      query All => Invoice[]",
        "      query All => Invoice[]\n        performer\n          ```csharp\n          return [];\n          ```",
        StringComparison.Ordinal);

    protected static string GraphQueryModel => """
        concept InvoiceId : Uuid
        policy Staff
          require role "Staff"
        module Sales
          authorize Staff
          feature Invoices
            slice StateView Listing
              readmodel Invoice
                invoiceId InvoiceId key
              graph Directory
                node InvoiceNode
                  invoiceId InvoiceId key
              query All => Invoice[] graph Directory
                match invoice:InvoiceNode
                return
                  invoiceId = invoice.invoiceId
            slice StateChange Issuing
              command Issue
                id String identifier
        """;
}
