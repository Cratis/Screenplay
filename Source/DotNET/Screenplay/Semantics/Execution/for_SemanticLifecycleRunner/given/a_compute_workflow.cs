// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution.for_SemanticLifecycleRunner.given;

public class a_compute_workflow : a_join_workflow
{
    protected const string Body = "return new { score = 80 };";
    protected const string Nodes = "  trigger Started manual\n    -> Risk\n  compute Risk\n    returns\n      score String\n    ```csharp\n    return new { score = 80 };\n    ```\n    high -> Tag\n    low -> Skip\n  action Tag invokes TagInvoice\n  action Skip invokes WriteOff";

    protected List<SemanticComputeContext> Contexts = [];
    protected compute_provider Provider = null!;
    protected SemanticComputeBodyResult Answer = SemanticComputeBodyResult.Computed("high", [new("score", SemanticValue.Text("80"))]);

    protected SemanticLifecycleSpecificationResult Verdict => Results.Single(result => result.Name == "JoinExpectation");

    void Establish() => Provider = new(context =>
    {
        Contexts.Add(context);
        return Answer;
    });

    protected void Run(string expectations) => Run(expectations, Provider);

    protected void Run(string expectations, ISemanticBodyExecutionProvider provider) => Run(Nodes, expectations, provider);

    protected void Run(string nodes, string expectations, ISemanticBodyExecutionProvider provider)
    {
        BindWorkflow(nodes, expectations);
        var bodies = Requirements.Select(requirement => new SemanticImplementationBody(requirement, Body));
        Results = SemanticLifecycleRunner.RunAll(Model, new SemanticEvaluator(provider, bodies), TestContext.Current.CancellationToken);
    }

    protected sealed class compute_provider(Func<SemanticComputeContext, SemanticComputeBodyResult> compute) : ISemanticBodyExecutionProvider
    {
        public ValueTask<SemanticBodyExecutionResult> EvaluateAsync(SemanticImplementationBody body, SemanticRuleContext context, CancellationToken cancellationToken) => new(new SemanticBodyExecutionResult(true));

        public ValueTask<SemanticComputeBodyResult> ComputeAsync(SemanticImplementationBody body, SemanticComputeContext context, CancellationToken cancellationToken) => new(compute(context));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    protected sealed class provider_without_compute : ISemanticBodyExecutionProvider
    {
        public ValueTask<SemanticBodyExecutionResult> EvaluateAsync(SemanticImplementationBody body, SemanticRuleContext context, CancellationToken cancellationToken) => new(new SemanticBodyExecutionResult(true));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
