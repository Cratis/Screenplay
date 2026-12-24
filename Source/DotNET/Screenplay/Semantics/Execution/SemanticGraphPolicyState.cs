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
        var reads = ReadModelsOf(query.Authorization).ToHashSet();
        if (reads.Count == 0) return ([], null);
        if (_plan.Value is not { } plan) return ([], "The model has no execution plan that can project the given events.");
        var facts = SemanticSpecificationFacts.From(plan, specification.Given, specification.WhenAppended, out var rejection);
        if (rejection is not null) return ([], $"The given events are rejected: {rejection}");
        try
        {
            facts = [.. facts.Select(fact => WithDeclaredSourceType(plan, fact))];
        }
        catch (InvalidSemanticContract exception)
        {
            return ([], $"The given events are rejected: {exception.Message}");
        }

        // Establishment skips a reducer that no provider can run, which would make its read model look absent instead of not evaluated.
        if (SemanticEvaluator.ReachedByHistory(plan, facts, SemanticReducerBodyExecution.For(evaluator), reads) is { } reducer)
        {
            return ([], $"Reducer '{reducer.Name}' has opaque transitions and requires a target provider to compute read-model state.");
        }

        return SemanticReducerBodyExecution.EstablishSpecificationWorld(evaluator, plan, facts) switch
        {
            SemanticAccepted accepted => (accepted.World.ReadModels, null),
            SemanticUnsupported unsupported => ([], $"The given events cannot be projected: {unsupported.Details}"),
            SemanticRejected rejected => ([], $"The given events are rejected: {rejected.Details}"),
            _ => ([], "The given events cannot be projected.")
        };
    }

    // A graph specification binds the source of an event that no command produces as text; the projections expect its declared type.
    static SemanticFact WithDeclaredSourceType(SemanticExecutionPlan plan, SemanticFact fact) =>
        fact is { Route: null, Context: { } context } && context.EventSource.Type == SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text)
            ? fact with { Context = context with { EventSource = context.EventSource with { Type = SemanticEvaluator.UnroutedSourceType(plan, fact, context, false) } } }
            : fact;

    IEnumerable<SemanticId> ReadModelsOf(SemanticAuthorization? authorization) => authorization switch
    {
        SemanticPolicyReference reference => model.Application.Policies.Where(policy => policy.Name == reference.Name && !policy.Reads.IsDefaultOrEmpty)
            .SelectMany(policy => policy.Reads).Select(read => read.ReadModel),
        SemanticLogicalAuthorization logical => ReadModelsOf(logical.Left).Concat(ReadModelsOf(logical.Right)),
        _ => []
    };
}
