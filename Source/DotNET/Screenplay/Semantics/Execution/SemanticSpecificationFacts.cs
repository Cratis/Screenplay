// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Turns the events of a lifecycle or graph specification into recorded facts.
/// </summary>
internal static class SemanticSpecificationFacts
{
    internal static ImmutableArray<SemanticFact> From(
        SemanticExecutionPlan plan,
        ImmutableArray<SemanticSpecificationEvent> given,
        SemanticSpecificationEvent? appended,
        out string? rejection)
    {
        rejection = null;
        try
        {
            return [.. given.Concat(appended is null ? [] : [appended])
                .Select(value => new SemanticFact(value.EventContract, value.EventSource?.Value ?? SemanticValue.Null, value.Values)
                {
                    Context = value.EventSource is null ? null : new(value.EventSource),
                    Route = plan.FormatFixtureRoute(value.Route)
                })
                .Select(fact => SemanticCaptureEvaluation.TakeEventSourceKey(plan, fact))];
        }
        catch (InvalidSemanticContract exception)
        {
            rejection = exception.Message;
            return [];
        }
    }
}
