// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Completeness.for_InputSurfaceCompleteness;

public class when_a_row_action_supplies_command_inputs : given.a_model
{
    [Theory]
    [InlineData("", "          with id from item.id", 0)]
    [InlineData("", "", 1)]
    [InlineData("        reason String", "          with id from item.id", 1)]
    void should_report_an_input_surface_gap_only_when_an_input_is_unbound(string extraProperty, string binding, int expectedWarnings)
    {
        Compile($"""
            concept BookId : Uuid
            module Library
              feature Catalog
                slice StateChange RemoveBook
                  command RemoveBook
                    id BookId identifier
            {extraProperty}
                slice StateView BookList
                  readmodel BookRow
                    id BookId key
                  query ListBooks => BookRow[]
                  screen Books
                    data BookRow[] via query ListBooks
                    action RemoveBook for item
                      label "Remove"
            {binding}
            """);

        var findings = ModelCompleteness.Check(Compilation, new([CompletenessCheck.InputSurfaces]));

        findings.Count(finding => finding.Code == DiagnosticCodes.ActionWithoutInputSurface).ShouldEqual(expectedWarnings);
    }
}
