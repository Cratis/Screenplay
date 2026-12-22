// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.for_Platform.given;

public class a_platform_model : Specification
{
    protected const string Standard = "platform standard";

    protected const string Model = """
        policy Staff
          require role "Staff"
        module Sales
          authorize Staff
          feature Invoices
            slice StateChange Issuing
              event InvoiceIssued
                invoiceId String
              command Issue
                invoiceId String
                produces InvoiceIssued
                  invoiceId = invoiceId
        agents
          tokens personal
          command Sales.Invoices.Issuing.Issue
            scope write
            description "Issue an invoice"
        """;

    protected ScreenplayCompiler Compiler;

    void Establish() => Compiler = new();
}
