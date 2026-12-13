// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_rehearsals : Specification
{
    const string Source =
        """
        audience Preview
        audience Rehearsers
        audience Testers

        provide region String from host

        policy RehearsalUsers
          require role "Tester"

        rehearsal Staging
          description "Against partners' test systems"
          available for Rehearsers or Testers
          available when $context.region == "Nordics"
          authorize RehearsalUsers
          overrides narrow for Testers and not Preview
            authorize RehearsalUsers
          grants Preview
          suspends Payments/Settlement

        rehearsal Load-Test
          overrides widen for Testers

        module Payments
          feature Settlement
            slice StateChange SettleInvoice
              event InvoiceSettled
                invoiceId Uuid
        """;

    string _printed;
    CompilationResult<ApplicationSyntax> _reparsed;

    void Because()
    {
        var compiler = new ScreenplayCompiler();
        var transported = (ApplicationSyntax)SyntaxJson.Deserialize(SyntaxJson.Serialize(compiler.Parse(Source).Value!));
        _printed = new ScreenplayPrinter().Print(transported);
        _reparsed = compiler.Compile(_printed);
    }

    [Fact]
    void should_print_the_rehearsal_in_canonical_form() => _printed.ShouldContain(
        "rehearsal Staging\n  description \"Against partners' test systems\"\n  available for Rehearsers or Testers\n  available when $context.region == \"Nordics\"\n" +
        "  authorize RehearsalUsers\n  overrides narrow for Testers and not Preview\n    authorize RehearsalUsers\n  grants Preview\n  suspends Payments/Settlement\n");

    [Fact] void should_print_a_rehearsal_without_a_preset() => _printed.ShouldContain("rehearsal Load-Test\n  overrides widen for Testers\n");
    [Fact] void should_compile_what_it_prints_with_only_the_rehearsal_nobody_may_select_reported() => _reparsed.Diagnostics.Select(_ => _.Code).ShouldContainOnly(DiagnosticCodes.RehearsalNotSelectable);
    [Fact] void should_keep_every_rehearsal() => _reparsed.Value!.Rehearsals.Select(_ => _.Name).ShouldEqual(["Staging", "Load-Test"]);
}
