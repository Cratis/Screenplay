// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.for_ScreenplayCompiler;

public class when_a_specification_depends_on_a_presence_test : given.a_compiler
{
    [Theory]
    [InlineData("note != null", "", false)]
    [InlineData("note != null", "note = \"call back\"", true)]
    [InlineData("note == null", "", true)]
    [InlineData("note == null", "note = \"call back\"", false)]
    [InlineData("other == null", "", true)]
    [InlineData("note == other", "", true)]
    [InlineData("note == \"x\"", "", true)]
    [InlineData("note != \"x\"", "", true)]
    [InlineData("status == null", "", true)]
    [InlineData("detail.code != null", "detail\n            code = \"x\"", true)]
    void should_refuse_only_an_outcome_the_input_rules_out(string condition, string input, bool reachable)
    {
        var source =
            $$"""
            type Detail
              code String optional
            module Billing
              feature Invoices
                slice StateChange AddingNotes
                  command AddNote
                    status String
                    note String optional
                    other String optional
                    detail Detail optional
                    produces when {{condition}}
                      NoteRecorded
                  event NoteRecorded
                  specification RecordsTheNote
                    when AddNote
                      {{input}}
                    then NoteRecorded
            """;
        _compiler.Compile(source).Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.UnreachableSpecificationOutcome).ShouldEqual(!reachable);
    }
}
