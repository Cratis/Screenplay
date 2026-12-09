// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner.when_a_protected_read_names_its_refusal;

public class with_quoted_text : given.a_protected_read_run
{
    void Because() => Run("reads Account message \"No such account\"", "\"No such account\"");

    [Fact] void should_pass_the_authored_refusal() => _run.Passed.ShouldBeTrue();
    [Fact] void should_refuse_with_the_authored_text() => ((SemanticRejected)_run.Execution).Details.ShouldEqual("No such account");
    [Fact] void should_report_it_as_a_validation_failure() => ((SemanticRejected)_run.Execution).ValidationFailures.Single().Message.ShouldEqual("No such account");
}
