// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.for_ScreenplayPrinter;

public class when_printing_a_presence_test : given.a_printer
{
    const string Source =
        """
        module Billing
          feature Invoices
            slice StateChange AddingNotes
              event NoteAdded
                note String
              event NoteSkipped

              command AddNote
                note String optional
                produces when note != null
                  NoteAdded
                    note = note
                produces when note == null
                  NoteSkipped
        """;

    RoundTripResult _roundtrip;

    void Because() => _roundtrip = RoundTrip(Source);

    [Fact] void should_compile_without_diagnostics() => _roundtrip.Original!.Diagnostics.ShouldBeEmpty();
    [Fact] void should_reparse_without_diagnostics() => _roundtrip.Reparsed.Diagnostics.ShouldBeEmpty();
    [Fact] void should_print_the_same_text_on_a_second_pass() => _roundtrip.PrintedAgain.ShouldEqual(_roundtrip.Printed);
    [Fact] void should_print_the_supplied_test() => _roundtrip.Printed.ShouldContain("produces when note != null");
    [Fact] void should_print_the_omitted_test() => _roundtrip.Printed.ShouldContain("produces when note == null");
    [Fact] void should_keep_null_as_a_literal() => Conditions().ShouldEachConformTo(condition => condition.Left == "note" && ((LiteralExpressionSyntax)condition.Right).Value == null);

    IEnumerable<ComparisonConditionSyntax> Conditions() =>
        _roundtrip.Reparsed.Value!.Modules.Single().Features.Single().Slices.Single().Commands.Single().Produces.Select(produced => (ComparisonConditionSyntax)produced.When!);
}
