// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing.for_RehearsalParser;

public class when_parsing_a_rehearsal : Specification
{
    const string Source =
        """
        audience Preview

        rehearsal Staging
          description "Against partners' test systems"
          grants Preview
          suspends Payments/Settlement

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId Uuid
        """;

    CompilationResult<ApplicationSyntax> _result;
    RehearsalSyntax _rehearsal;

    void Because()
    {
        _result = new ScreenplayCompiler().Compile(Source);
        _rehearsal = _result.Value!.Rehearsals.Single();
    }

    [Fact] void should_only_report_that_nobody_may_select_it_outside_development() => _result.Diagnostics.Select(_ => (_.Code, _.Severity)).ShouldContainOnly((DiagnosticCodes.RehearsalNotSelectable, DiagnosticSeverity.Information));
    [Fact] void should_have_no_access_gates() => (_rehearsal.Available.Any() || _rehearsal.Authorize is not null || _rehearsal.Overrides is not null).ShouldBeFalse();
    [Fact] void should_read_the_name() => _rehearsal.Name.ShouldEqual("Staging");
    [Fact] void should_read_the_description() => _rehearsal.Description.ShouldEqual("Against partners' test systems");
    [Fact] void should_read_the_audience_it_grants() => _rehearsal.Grants.Select(_ => _.Audience).ShouldContainOnly("Preview");
    [Fact] void should_read_the_part_it_suspends() => _rehearsal.Suspends.Select(_ => _.Path).ShouldContainOnly("Payments/Settlement");
}
