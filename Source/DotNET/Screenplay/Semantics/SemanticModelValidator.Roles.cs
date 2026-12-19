// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static partial class SemanticModelValidator
{
    // ESM v78 construct: the roles an application declares.
    internal static bool UsesRoles(SemanticApplication application) => !application.Roles.IsDefaultOrEmpty;

    static void ValidateRoleVersion(SemanticApplication application, SemanticVersion version)
    {
        ValidateFeatureVersion(
            UsesRoles(application),
            version,
            SemanticVersion.V78,
            "An ESM v78 model must declare a role.",
            "Role declarations require ESM v78.");
        if (UsesRoles(application)) ValidateRoles(application);
    }

    static void ValidateRoles(SemanticApplication application)
    {
        var roles = new Dictionary<string, SemanticRole>(StringComparer.Ordinal);
        foreach (var role in application.Roles)
        {
            if (string.IsNullOrEmpty(role.Name)) throw new InvalidSemanticContract("A role must have a name.");
            if (!roles.TryAdd(role.Name, role)) throw new InvalidSemanticContract($"Role '{role.Name}' is declared more than once; role names compare case-sensitively.");
            if (role.Carries.IsDefault || role.Carries.Any(string.IsNullOrEmpty)) throw new InvalidSemanticContract($"Role '{role.Name}' must carry named roles.");
        }

        foreach (var role in application.Roles)
        {
            if (Carries(role.Name, name => name == role.Name, roles, new HashSet<string>(StringComparer.Ordinal))) throw new InvalidSemanticContract($"Role '{role.Name}' carries itself.");
        }

        ValidateOperatorOnlyCarries(roles);
    }

    static void ValidateOperatorOnlyCarries(Dictionary<string, SemanticRole> roles)
    {
        foreach (var role in roles.Values.Where(role => !role.OperatorOnly))
        {
            if (Carries(role.Name, name => roles.TryGetValue(name, out var carried) && carried.OperatorOnly, roles, new HashSet<string>(StringComparer.Ordinal)))
            {
                throw new InvalidSemanticContract($"Role '{role.Name}' is not operator only but carries an operator-only role.");
            }
        }
    }

    static bool Carries(string current, Func<string, bool> matches, Dictionary<string, SemanticRole> roles, HashSet<string> visited) =>
        roles.TryGetValue(current, out var role) && visited.Add(current) &&
        role.Carries.Any(carried => matches(carried) || Carries(carried, matches, roles, visited));
}
