// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Mcp.for_McpConnection;

public class when_finding_references_to_a_screen_dialog : given.a_connection
{
    JsonElement _result;

    void Establish()
    {
        File.WriteAllText(Path.Combine(RootPath, "application.play"), """
            module Billing
              feature Invoices
                slice StateView Browse
                  screen InvoiceList
                    toolbar actions
                      item details dialog screen InvoiceDetails
                    on click
                      open dialog screen InvoiceDetails
                  screen InvoiceDetails
                    fits dialog
            """);
        Initialize();
    }

    void Because() => _result = Call("find-references", new { address = "Billing.Invoices.Browse.InvoiceDetails", kind = "Screen" }).GetProperty("result").GetProperty("structuredContent");

    [Fact] void should_resolve_both_openers() => _result.GetProperty("references").GetArrayLength().ShouldEqual(2);
}
