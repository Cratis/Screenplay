// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Semantics.for_SemanticModelBinder.when_binding_billing_specifications;

public class and_a_command_value_is_null : given.a_semantic_binder
{
    const string Source =
        """
        module Invoicing
          feature Invoices
            slice StateChange RegisterInvoice
              command RegisterInvoice
                invoiceNumber String?
                produces InvoiceRegistered
                  invoiceNumber = invoiceNumber
              event InvoiceRegistered
                invoiceNumber String?
              specification NullCommandValue
                when RegisterInvoice
                  invoiceNumber = null
                then InvoiceRegistered
                  invoiceNumber = "INV-000123"
        """;

    CompilationResult<SemanticCompilation> _result;

    void Because() => _result = Bind(Source);

    [Fact] void should_report_the_chronicle_null_rule() => _result.Diagnostics.Any(_ => _.Code == DiagnosticCodes.NullSpecificationFact).ShouldBeTrue();
    [Fact] void should_suggest_omitting_the_property_and_testing_for_it() => _result.Diagnostics.Single(_ => _.Code == DiagnosticCodes.NullSpecificationFact).Message.ShouldContain("produces when <property> != null");
}
