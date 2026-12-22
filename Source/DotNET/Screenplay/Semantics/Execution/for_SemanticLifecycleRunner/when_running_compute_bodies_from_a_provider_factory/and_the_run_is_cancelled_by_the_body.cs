// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.when_running_compute_bodies_from_a_provider_factory;

public class and_the_run_is_cancelled_by_the_body : given.a_compute_workflow_run_from_a_factory
{
    readonly CancellationTokenSource _cancellation = new();
    Exception _error = null!;

    void Establish() => Provider = new(_ =>
    {
        _cancellation.Cancel();
        return Answer;
    });

    void Because() => _error = Catch.Exception(() => RunFromFactory("    then completes", _cancellation.Token));

    void Destroy() => _cancellation.Dispose();

    [Fact] void should_stop_the_run() => _error.ShouldBeOfExactType<OperationCanceledException>();

    [Fact] void should_dispose_the_provider() => (Created, Disposed).ShouldEqual((1, 1));
}
