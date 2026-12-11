// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Serialization;

namespace Cratis.Screenplay.Printing.for_ScreenplayPrinter;

public class when_round_tripping_rehearsals : Specification
{
    const string Source =
        """
        audience Preview

        rehearsal Staging
          description "Against partners' test systems"
          grants Preview
          suspends Payments/Settlement

        rehearsal Load-Test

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

    [Fact] void should_print_the_rehearsal_in_canonical_form() => _printed.ShouldContain("rehearsal Staging\n  description \"Against partners' test systems\"\n  grants Preview\n  suspends Payments/Settlement\n");
    [Fact] void should_print_a_rehearsal_without_a_preset() => _printed.ShouldContain("rehearsal Load-Test\n");
    [Fact] void should_compile_what_it_prints() => _reparsed.Diagnostics.ShouldBeEmpty();
    [Fact] void should_keep_every_rehearsal() => _reparsed.Value!.Rehearsals.Select(_ => _.Name).ShouldEqual(["Staging", "Load-Test"]);
}
