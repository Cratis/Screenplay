// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Decides whether a caller may run a query that reads a graph, with the same policy evaluation every other query uses, so a graph query
/// is no more open than the policy it declares.
/// </summary>
public static class SemanticGraphQueryAuthorization
{
    /// <summary>
    /// Decides whether the caller may run the query.
    /// </summary>
    /// <param name="query">The graph query.</param>
    /// <param name="plan">The execution plan of the model, which carries the declared policies.</param>
    /// <param name="caller">The caller.</param>
    /// <returns><c>null</c> when the caller may run it; otherwise why not. Use the argument-taking overload when the policy depends on a <c>by</c> argument.</returns>
    public static string? Refusal(SemanticGraphQuery query, SemanticExecutionPlan plan, SemanticCaller caller) =>
        Refusal(query, plan, caller, new Dictionary<string, SemanticValue>(StringComparer.Ordinal));

    /// <summary>
    /// Decides whether the caller may run the query with the supplied arguments.
    /// </summary>
    /// <param name="query">The graph query.</param>
    /// <param name="plan">The execution plan of the model, which carries the declared policies.</param>
    /// <param name="caller">The caller.</param>
    /// <param name="arguments">The same named argument values that will be used to run the query.</param>
    /// <returns>
    /// <c>null</c> when the caller may run it; otherwise why not. A policy that reads recorded state cannot be evaluated here, so the caller is
    /// refused unless another branch of an <c>or</c> allows it; use the overload that takes the read model instances.
    /// </returns>
    public static string? Refusal(SemanticGraphQuery query, SemanticExecutionPlan plan, SemanticCaller caller, IReadOnlyDictionary<string, SemanticValue> arguments) =>
        Refusal(new Evaluator(plan.Model.Application).Evaluate(query, caller, arguments, [], "No read model instances were supplied."));

    /// <summary>
    /// Decides whether the caller may run the query with the supplied arguments and the recorded state its policies read.
    /// </summary>
    /// <param name="query">The graph query.</param>
    /// <param name="plan">The execution plan of the model, which carries the declared policies.</param>
    /// <param name="caller">The caller.</param>
    /// <param name="arguments">The same named argument values that will be used to run the query.</param>
    /// <param name="readModels">The current read model instances the policies read. A missing instance denies, as it does for other queries.</param>
    /// <returns><c>null</c> when the caller may run it; otherwise why not.</returns>
    public static string? Refusal(
        SemanticGraphQuery query,
        SemanticExecutionPlan plan,
        SemanticCaller caller,
        IReadOnlyDictionary<string, SemanticValue> arguments,
        ImmutableArray<SemanticReadModelInstance> readModels) =>
        Refusal(new Evaluator(plan.Model.Application).Evaluate(query, caller, arguments, readModels));

    internal static string UnsupportedReason(SemanticPolicyDecision decision) =>
        decision.Details ?? $"Policy '{decision.Policy}' has an opaque predicate and requires a target provider.";

    static string? Refusal(SemanticPolicyDecision decision) => decision.Outcome switch
    {
        SemanticPolicyOutcome.Allow => null,
        SemanticPolicyOutcome.Unsupported => UnsupportedReason(decision),
        _ => "Caller is not authorized."
    };

    internal sealed record Evaluator(
        SemanticApplication Application,
        SemanticPolicyBodyExecution? Policies = null,
        CancellationToken CancellationToken = default)
    {
        internal SemanticPolicyDecision Evaluate(
            SemanticGraphQuery query,
            SemanticCaller? caller,
            IReadOnlyDictionary<string, SemanticValue> arguments,
            ImmutableArray<SemanticReadModelInstance> readModels,
            string? stateUnavailable = null)
        {
            var properties = query.Arguments.Where(argument => argument.IsKey)
                .Select(argument => new SemanticProperty(default, argument.Name, argument.Type, false)).ToArray();
            var artifact = arguments.Where(argument => properties.Any(property => property.Name == argument.Key)).ToDictionary(StringComparer.Ordinal);
            return SemanticPolicyEvaluation.Evaluate(query.Authorization, Application, caller, artifact, null, properties, bodies: Policies, readModels: readModels, stateUnavailable: stateUnavailable, cancellationToken: CancellationToken);
        }
    }
}
