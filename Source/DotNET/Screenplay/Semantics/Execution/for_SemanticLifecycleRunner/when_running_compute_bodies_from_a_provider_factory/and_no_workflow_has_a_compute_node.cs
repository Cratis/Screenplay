// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies_from_a_provider_factory;

public class and_no_workflow_has_a_compute_node : given.a_compute_workflow_run_from_a_factory
{
    void Because() => RunFromFactory("  trigger Started manual\n    -> Tag\n  action Tag invokes TagInvoice", "    then invokes TagInvoice\n    then completes", TestContext.Current.CancellationToken);

    [Fact] void should_pass() => Verdict.Failures.ShouldBeEmpty();

    [Fact] void should_not_create_a_provider() => Created.ShouldEqual(0);
}
