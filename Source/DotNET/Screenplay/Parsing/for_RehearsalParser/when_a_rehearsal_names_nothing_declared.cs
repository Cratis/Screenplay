// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_a_rehearsal_names_nothing_declared : Specification
{
    const string Source =
        """
        rehearsal Staging
          grants Preview
          suspends Payments
          suspends Billing/Settlement
          suspends Billing/Invoicing/Missing

        module Billing
          feature Invoicing
            slice StateChange SendInvoice
              event InvoiceSent
                invoiceId Uuid
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_report_the_undeclared_audience() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.UnknownRehearsalAudience).ShouldEqual(1);
    [Fact] void should_report_every_path_that_names_no_part() => _result.Diagnostics.Count(_ => _.Code == DiagnosticCodes.UnknownRehearsalPart).ShouldEqual(3);
}
