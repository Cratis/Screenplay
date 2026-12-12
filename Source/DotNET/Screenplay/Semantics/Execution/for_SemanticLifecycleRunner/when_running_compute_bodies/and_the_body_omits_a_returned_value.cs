// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies;

public class and_the_body_omits_a_returned_value : given.a_compute_workflow
{
    void Establish() => Answer = SemanticComputeBodyResult.Computed("high", []);

    void Because() => Run("    then completes");

    [Fact] void should_fail_with_the_diagnostic() => Verdict.Failures.ShouldContain(failure => failure.Contains("must return exactly"));
}
