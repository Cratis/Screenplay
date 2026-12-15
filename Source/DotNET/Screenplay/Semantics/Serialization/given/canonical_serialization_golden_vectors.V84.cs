// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Ui;
using Cratis.Screenplay.Workspaces;

namespace Cratis.Screenplay.Semantics.Serialization.given;

public static partial class canonical_serialization_golden_vectors
{
    public static byte[] EsmV84Bytes => ReadResource("Cratis.Screenplay.Semantics.Serialization.Golden.full-esm-v84.json");

    public static ExecutableSemanticModel CreateSemanticModelV84()
    {
        const string source = """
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
                    on click
                      open dialog screen InvoiceDetails
                        with invoiceId from item.invoiceId
                  screen InvoiceDetails
                    title "Invoice"
                    fits dialog
                    data Invoice via query GetInvoice by invoiceId
                    on click
                      close dialog
            """;
        var workspace = ScreenplayWorkspace.Create("Billing",
            [WorkspaceDocument.Create("model", PortablePlayPath.Parse("model.play"), Encoding.UTF8.GetBytes(source))],
            SemanticIdentityCatalog.Empty(ApplicationIdentity.Create("Billing")));
        var result = ExecutableScreens.Admit(workspace);
        return result.Compilation?.Model ?? throw new InvalidSemanticContract(string.Join("; ", result.Refusals));
    }
}
