// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics.Execution;

internal static class SemanticStreamDecisionProjection
{
    internal static (IReadOnlyList<SemanticReadModelInstance> Rows, SemanticExecutionFailure? Failure) Fold(
        SemanticExecutionPlan plan,
        IEnumerable<SemanticFact> facts,
        SemanticId model,
        SemanticEventRoute route,
        CancellationToken cancellationToken)
    {
        // Route-keyed state is derived from committed facts, never from ordinary rows or given read models.
        // Replay also works with worlds restored by consumers through SemanticWorld.Create.
        var rows = new List<SemanticReadModelInstance>();
        var observed = new List<SemanticFact>();
        var validator = new SemanticValueValidator(
            plan.Model.Application.Concepts.ToDictionary(concept => concept.Id),
            plan.Model.Application.Types.ToDictionary(type => type.Id),
            memoize: true);
        var projection = new SemanticFactProjection(plan, validator, rows, observed, []);
        foreach (var fact in facts.Where(fact => fact.Route == route))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (projection.Apply(fact, model) is { } failure) return ([], failure);
            observed.Add(fact);
        }
        return (rows, null);
    }
}
