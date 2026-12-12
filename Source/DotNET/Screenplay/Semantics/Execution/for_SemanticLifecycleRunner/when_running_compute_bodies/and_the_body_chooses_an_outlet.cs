// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies;

public class and_the_body_chooses_an_outlet : given.a_compute_workflow
{
    void Because() => Run("    then invokes TagInvoice\n    then completes");

    [Fact] void should_follow_the_chosen_outlet() => Verdict.Failures.ShouldBeEmpty();

    [Fact] void should_give_the_body_the_workflow_and_node() => (Contexts.Single().Workflow, Contexts.Single().Node).ShouldEqual(("Collect", "Risk"));
}
