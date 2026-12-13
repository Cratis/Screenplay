// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_a_rehearsal_suspends_a_module_a_feature_and_a_slice : Specification
{
    const string Source =
        """
        rehearsal Staging
          suspends Billing
          suspends Billing/Invoicing
          suspends Billing/Invoicing/Reminders
          suspends Billing/Invoicing/Reminders/SendReminder

        module Billing
          feature Invoicing
            slice StateChange SendInvoice
              event InvoiceSent
                invoiceId Uuid
            feature Reminders
              slice StateChange SendReminder
                event ReminderSent
                  invoiceId Uuid
        """;

    CompilationResult<ApplicationSyntax> _result;

    void Because() => _result = new ScreenplayCompiler().Compile(Source);

    [Fact] void should_resolve_every_path() => _result.Diagnostics.Where(_ => _.Severity != DiagnosticSeverity.Information).ShouldBeEmpty();
}
