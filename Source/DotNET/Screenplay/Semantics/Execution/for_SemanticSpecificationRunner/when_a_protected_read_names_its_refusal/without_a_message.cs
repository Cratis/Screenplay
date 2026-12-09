// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticSpecificationRunner.when_a_protected_read_names_its_refusal;

public class without_a_message : given.a_protected_read_run
{
    void Because() => Run("reads Account", "\"Account does not exist.\"");

    [Fact] void should_pass_with_the_generated_text() => _run.Passed.ShouldBeTrue();
    [Fact] void should_refuse_with_the_generated_text() => ((SemanticRejected)_run.Execution).Details.ShouldEqual("Account does not exist.");
}
