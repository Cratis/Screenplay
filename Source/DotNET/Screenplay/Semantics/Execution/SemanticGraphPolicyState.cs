// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Projects the recorded state that the policies of a graph query read, from the events of a graph specification.
/// </summary>
/// <param name="model">The executable semantic model.</param>
/// <param name="evaluator">The evaluator that projects the events.</param>
internal sealed class SemanticGraphPolicyState(ExecutableSemanticModel model, ISemanticEvaluator evaluator)
{
    readonly Lazy<SemanticExecutionPlan?> _plan = new(() => SemanticExecutionPlan.CompileForSpecifications(model).Plan);

    internal (ImmutableArray<SemanticReadModelInstance> ReadModels, string? Unavailable) For(SemanticGraphQuery query, SemanticGraphSpecification specification)
    {
        if (!ReadsState(query.Authorization)) return ([], null);
        if (_plan.Value is not { } plan) return ([], "The model has no execution plan that can project the given events.");
        var facts = SemanticSpecificationFacts.From(plan, specification.Given, specification.WhenAppended, out var rejection);
        if (rejection is not null) return ([], $"The given events are rejected: {rejection}");
        return SemanticReducerBodyExecution.EstablishSpecificationWorld(evaluator, plan, facts) switch
        {
            SemanticAccepted accepted => (accepted.World.ReadModels, null),
            SemanticUnsupported unsupported => ([], $"The given events cannot be projected: {unsupported.Details}"),
            SemanticRejected rejected => ([], $"The given events are rejected: {rejected.Details}"),
            _ => ([], "The given events cannot be projected.")
        };
    }

    bool ReadsState(SemanticAuthorization? authorization) => authorization switch
    {
        SemanticPolicyReference reference => model.Application.Policies.Any(policy => policy.Name == reference.Name && !policy.Reads.IsDefaultOrEmpty),
        SemanticLogicalAuthorization logical => ReadsState(logical.Left) || ReadsState(logical.Right),
        _ => false
    };
}
