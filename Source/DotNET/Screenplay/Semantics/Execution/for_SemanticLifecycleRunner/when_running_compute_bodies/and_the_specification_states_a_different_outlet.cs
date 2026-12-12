// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies;

public class and_the_specification_states_a_different_outlet : given.a_compute_workflow
{
    void Because() => Run("    outcome Risk low\n    then completes");

    [Fact] void should_report_the_disagreement() => Verdict.Failures.ShouldContain(failure => failure.Contains("expects 'Risk' to take 'low'"));
}
