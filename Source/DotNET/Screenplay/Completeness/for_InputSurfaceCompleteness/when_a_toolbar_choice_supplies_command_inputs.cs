// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Completeness.for_InputSurfaceCompleteness;

public class when_a_toolbar_choice_supplies_command_inputs : given.a_model
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("        reason String", 1)]
    void should_report_a_gap_only_when_a_required_input_is_not_picked(string extraProperty, int expectedWarnings)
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
                    toolbar actions
                      item remove action RemoveBook for screen
                        choose id from query ListBooks show id
            """);

        var findings = ModelCompleteness.Check(Compilation, new([CompletenessCheck.InputSurfaces]));

        findings.Count(finding => finding.Code == DiagnosticCodes.ActionWithoutInputSurface).ShouldEqual(expectedWarnings);
        findings.Any(finding => finding.Code == DiagnosticCodes.CommandWithoutInputSurface).ShouldBeFalse();
    }
}
