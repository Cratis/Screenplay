// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    // ESM v49 construct: a policy state condition that compares with the caller's identifier, or a caller fixture that names one.
    internal static bool UsesCallerIdentity(SemanticApplication application) =>
        application.Policies.Any(policy => UsesCallerIdentity(policy.Condition)) ||
        application.Modules.SelectMany(module => module.Features).SelectMany(Slices).SelectMany(slice => slice.Specifications).Any(specification => specification.GivenCaller?.Id is not null);

    internal static bool UsesCallerIdentity(SemanticPolicyCondition condition) => UsesStateOperand(condition, operand => operand.CallerId);

    // ESM v87 construct: a policy state condition that compares with the caller's user name. The fixture member that names one is ESM v83.
    internal static bool UsesCallerUserName(SemanticApplication application) =>
        application.Policies.Any(policy => UsesCallerUserName(policy.Condition));

    internal static bool UsesCallerUserName(SemanticPolicyCondition condition) => UsesStateOperand(condition, operand => operand.CallerUserName);

    // Only a policy state condition admits these; the evaluators of every other condition have no caller to resolve them from.
    static bool IsCallerOperand(SemanticConditionOperand? operand) => operand is { CallerId: true } or { CallerUserName: true };

    // The canonical bytes carry one kind of operand, so a mixed one would silently lose content when written.
    static bool IsMixedCallerOperand(SemanticConditionOperand operand) =>
        IsCallerOperand(operand) &&
        operand != new SemanticConditionOperand(default, null) { CallerId = true } &&
        operand != new SemanticConditionOperand(default, null) { CallerUserName = true };

    static bool UsesStateOperand(SemanticPolicyCondition condition, Func<SemanticConditionOperand, bool> matches) => condition switch
    {
        SemanticStatePolicyCondition state => UsesStateOperand(state.Condition, matches),
        SemanticNotPolicyCondition not => UsesStateOperand(not.Operand, matches),
        SemanticLogicalPolicyCondition logical => UsesStateOperand(logical.Left, matches) || UsesStateOperand(logical.Right, matches),
        _ => false
    };

    static bool UsesStateOperand(SemanticCondition condition, Func<SemanticConditionOperand, bool> matches) => condition switch
    {
        SemanticComparison comparison => matches(comparison.Left) || matches(comparison.Right),
        SemanticLogicalCondition logical => UsesStateOperand(logical.Left, matches) || UsesStateOperand(logical.Right, matches),
        _ => false
    };

    static void ValidateCallerIdentityVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            UsesCallerIdentity(application),
            version,
            SemanticVersion.V49,
            "An ESM v49 model must compare a policy state condition with the caller's identifier or name one in a caller fixture.",
            "A policy state condition that compares with the caller's identifier, or a caller fixture that names one, requires ESM v49.");

    static void ValidateCallerUserNameVersion(SemanticApplication application, SemanticVersion version) =>
        ValidateFeatureVersion(
            UsesCallerUserName(application),
            version,
            EsmSchemaV87Support.Semantic,
            "An ESM v87 model must compare a policy state condition with the caller's user name.",
            "A policy state condition that compares with the caller's user name requires ESM v87.");
}
