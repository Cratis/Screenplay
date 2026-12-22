// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Decides which authorizations may name an anonymous policy next to other policies.
/// </summary>
/// <remarks>
/// An anonymous policy always holds, so combined with <c>and</c> the other policies decide. Anywhere below an <c>or</c> it
/// would make the other side of that <c>or</c> irrelevant, which silently loses what was written.
/// </remarks>
internal static class AnonymousComposites
{
    // No semantic version admits a composite yet.
    internal static bool AdmittedIn(SemanticVersion version) => false;

    internal static bool Uses(SemanticApplication application) =>
        SemanticModelValidator.SlicesOf(application).Any(slice =>
            slice.Commands.Any(command => IsComposite(command.Authorization, application.Policies)) ||
            slice.Queries.Any(query => IsComposite(query.Authorization, application.Policies)) ||
            (!slice.PerformedQueries.IsDefault && slice.PerformedQueries.Any(query => IsComposite(query.Authorization, application.Policies))));

    internal static bool IsAccepted(SemanticAuthorization? authorization, ImmutableArray<SemanticPolicy> policies)
    {
        if (authorization is not SemanticLogicalAuthorization) return true;
        var operands = Conjuncts(authorization).ToArray();

        return operands.All(operand => operand is SemanticPolicyReference || !ReferencesAnonymous(operand, policies)) &&
            operands.Any(operand => !IsAnonymous(operand, policies)) &&
            (!ReferencesAnonymous(authorization, policies) || MapsEachInputOnce(authorization));
    }

    internal static bool IsAnonymous(SemanticAuthorization? authorization, ImmutableArray<SemanticPolicy> policies) =>
        authorization is SemanticPolicyReference reference &&
        policies.Any(policy => policy.Name == reference.Name && policy.Condition is SemanticAnonymousCondition);

    internal static bool ReferencesAnonymous(SemanticAuthorization? authorization, ImmutableArray<SemanticPolicy> policies) => authorization switch
    {
        SemanticPolicyReference => IsAnonymous(authorization, policies),
        SemanticLogicalAuthorization logical => ReferencesAnonymous(logical.Left, policies) || ReferencesAnonymous(logical.Right, policies),
        _ => false
    };

    // In a composite naming an anonymous policy, a policy with input mappings is referenced once and maps each input once.
    static bool MapsEachInputOnce(SemanticAuthorization authorization)
    {
        var references = References(authorization).ToArray();

        return references.All(reference => reference.Mappings.IsDefaultOrEmpty ||
            (references.Count(other => other.Name == reference.Name) == 1 &&
            reference.Mappings.Select(mapping => mapping.Input).Distinct(StringComparer.Ordinal).Count() == reference.Mappings.Length));
    }

    static IEnumerable<SemanticPolicyReference> References(SemanticAuthorization authorization) => authorization switch
    {
        SemanticPolicyReference reference => [reference],
        SemanticLogicalAuthorization logical => References(logical.Left).Concat(References(logical.Right)),
        _ => []
    };

    static bool IsComposite(SemanticAuthorization? authorization, ImmutableArray<SemanticPolicy> policies) =>
        authorization is SemanticLogicalAuthorization && ReferencesAnonymous(authorization, policies);

    static IEnumerable<SemanticAuthorization> Conjuncts(SemanticAuthorization authorization) =>
        authorization is SemanticLogicalAuthorization { Operator: SemanticLogicalOperator.And } logical
            ? Conjuncts(logical.Left).Concat(Conjuncts(logical.Right))
            : [authorization];
}
