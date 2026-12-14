// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    // ESM v49 construct: a policy state condition that compares with the caller's identifier, or a caller fixture that names one.
    internal static bool UsesCallerIdentity(SemanticApplication application) =>
        application.Policies.Any(policy => UsesCallerIdentity(policy.Condition)) ||
        application.Modules.SelectMany(module => module.Features).SelectMany(Slices).SelectMany(slice => slice.Specifications).Any(specification => specification.GivenCaller?.Id is not null);

    internal static bool UsesCallerIdentity(SemanticPolicyCondition condition) => condition switch
    {
        SemanticStatePolicyCondition state => UsesCallerIdentity(state.Condition),
        SemanticNotPolicyCondition not => UsesCallerIdentity(not.Operand),
        SemanticLogicalPolicyCondition logical => UsesCallerIdentity(logical.Left) || UsesCallerIdentity(logical.Right),
        _ => false
    };

    static bool UsesCallerIdentity(SemanticCondition condition) => condition switch
    {
        SemanticComparison comparison => comparison.Left.CallerId || comparison.Right.CallerId,
        SemanticLogicalCondition logical => UsesCallerIdentity(logical.Left) || UsesCallerIdentity(logical.Right),
        _ => false
    };

    static void ValidateCallerIdentityVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            UsesCallerIdentity(application),
            version,
            SemanticVersion.V49,
            "An ESM v49 model must compare a policy state condition with the caller's identifier or name one in a caller fixture.",
            "A policy state condition that compares with the caller's identifier, or a caller fixture that names one, requires ESM v49.");
}
