// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics.for_SemanticModelBinder.given;

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner;

public class when_asserting_an_event_with_an_omitted_optional_value : a_semantic_binder
{
    const string Source =
        """
        module Notes
          feature Notes
            slice StateChange AddingNotes
              command AddNote
                noteId String
                comment String optional
                produces NoteAdded
                  for noteId
                  noteId = noteId
                  comment = comment
                produces NoteFiled
                  for noteId
                  noteId = noteId
              event NoteAdded
                noteId String
                comment String optional
              event NoteFiled
                noteId String
              specification LeftOut
                when AddNote noteId = "N-1"
                then NoteAdded noteId = "N-1"
                then NoteFiled noteId = "N-1"
              specification LeftOutInAnyOrder
                when AddNote noteId = "N-1"
                then events in any order
                then NoteFiled noteId = "N-1"
                then NoteAdded noteId = "N-1"
              specification SuppliedButNotAsserted
                when AddNote noteId = "N-1"
                  comment = "Hello"
                then NoteAdded noteId = "N-1"
                then NoteFiled noteId = "N-1"
              specification AssertedButNotSupplied
                when AddNote noteId = "N-1"
                then NoteAdded noteId = "N-1"
                  comment = "Hello"
                then NoteFiled noteId = "N-1"
        """;

    [Theory]
    [InlineData("LeftOut")]
    [InlineData("LeftOutInAnyOrder")]
    void should_pass_when_the_event_has_no_value(string name) => Run(name).Failures.ShouldBeEmpty();

    [Theory]
    [InlineData("SuppliedButNotAsserted", "comment: expected <missing>, actual \"Hello\"")]
    [InlineData("AssertedButNotSupplied", "comment: expected \"Hello\", actual null")]
    void should_fail_when_the_value_differs(string name, string difference)
    {
        var failures = Run(name).Failures;
        failures.Length.ShouldEqual(1);
        failures[0].ShouldContain(difference);
    }

    SemanticSpecificationRun Run(string name)
    {
        var bound = Bind(Source);
        bound.Diagnostics.ShouldBeEmpty();
        var plan = SemanticExecutionPlan.Compile(bound.Value!.Model).Plan!;
        var specification = plan.Specifications.Values.Single(specification => specification.Name == name);
        return new SemanticSpecificationRunner().RunCore(plan, specification.Id, new SemanticSpecificationDifferences(plan));
    }
}
