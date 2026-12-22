// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies_from_a_provider_factory;

public class and_the_specification_states_a_different_outlet : given.a_compute_workflow_run_from_a_factory
{
    void Because() => RunFromFactory("    outcome Risk low\n    then completes", TestContext.Current.CancellationToken);

    [Fact] void should_report_the_disagreement() => Verdict.Failures.ShouldContain(failure => failure.Contains("expects 'Risk' to take 'low'"));
}
