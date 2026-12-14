// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    internal static bool UsesGroups(SemanticApplication application) =>
        !application.Groups.IsDefaultOrEmpty || application.Policies.Any(policy => UsesGroupCondition(policy.Condition));

    static bool UsesGroupCondition(SemanticPolicyCondition condition) => condition switch
    {
        SemanticGroupCondition => true,
        SemanticNotPolicyCondition not => UsesGroupCondition(not.Operand),
        SemanticLogicalPolicyCondition logical => UsesGroupCondition(logical.Left) || UsesGroupCondition(logical.Right),
        _ => false
    };

    static void ValidateGroupVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesGroups(application),
            version,
            SemanticVersion.V80,
            "An ESM v80 model must declare a group or require one.",
            "Groups require ESM v80.");
        if (application.Groups.IsDefaultOrEmpty) return;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in application.Groups)
        {
            if (string.IsNullOrEmpty(group.Name)) throw new InvalidSemanticContract("A group must have a name.");
            if (!names.Add(group.Name)) throw new InvalidSemanticContract($"Group '{group.Name}' is declared more than once; group names compare case-sensitively.");
        }
    }
}
