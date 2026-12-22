// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies_from_a_provider_factory;

public class and_the_body_chooses_an_outlet : given.a_compute_workflow_run_from_a_factory
{
    void Because() => RunFromFactory("    then invokes TagInvoice\n    then completes", TestContext.Current.CancellationToken);

    [Fact] void should_follow_the_chosen_outlet() => Verdict.Failures.ShouldBeEmpty();

    [Fact] void should_run_the_body() => Contexts.Single().Node.ShouldEqual("Risk");

    [Fact] void should_create_and_dispose_one_provider() => (Created, Disposed).ShouldEqual((1, 1));
}
