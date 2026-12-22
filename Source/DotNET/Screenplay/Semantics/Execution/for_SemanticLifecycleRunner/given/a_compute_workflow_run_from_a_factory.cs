// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.given;

public class a_compute_workflow_run_from_a_factory : a_compute_workflow
{
    protected int Created;
    protected int Disposed;

    protected void RunFromFactory(string expectations, CancellationToken cancellationToken) => RunFromFactory(Nodes, expectations, cancellationToken);

    protected void RunFromFactory(string nodes, string expectations, CancellationToken cancellationToken)
    {
        BindWorkflow(nodes, expectations);
        var bodies = Requirements.Select(requirement => new SemanticImplementationBody(requirement, Body));
        Results = SemanticLifecycleRunner.RunAll(Model, new SemanticEvaluator(new factory(this), bodies), cancellationToken);
    }

    sealed class factory(a_compute_workflow_run_from_a_factory context) : ISemanticBodyExecutionProviderFactory
    {
        public ValueTask<ISemanticBodyExecutionProvider> CreateAsync(SemanticApplication application, IReadOnlyDictionary<string, SemanticImplementationBody> bodies, CancellationToken cancellationToken)
        {
            context.Created++;
            return new(new disposable_provider(context));
        }
    }

    sealed class disposable_provider(a_compute_workflow_run_from_a_factory context) : ISemanticBodyExecutionProvider
    {
        public ValueTask<SemanticBodyExecutionResult> EvaluateAsync(SemanticImplementationBody body, SemanticRuleContext rule, CancellationToken cancellationToken) => new(new SemanticBodyExecutionResult(true));

        public ValueTask<SemanticComputeBodyResult> ComputeAsync(SemanticImplementationBody body, SemanticComputeContext compute, CancellationToken cancellationToken) => context.Provider.ComputeAsync(body, compute, cancellationToken);

        public ValueTask DisposeAsync()
        {
            context.Disposed++;
            return ValueTask.CompletedTask;
        }
    }
}
