// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies;

public class and_the_provider_does_not_implement_compute : given.a_compute_workflow
{
    void Because() => Run("    then completes", new provider_without_compute());

    [Fact] void should_report_that_the_body_cannot_run() => Verdict.Failures.ShouldContain(failure => failure.Contains("cannot run"));
}
