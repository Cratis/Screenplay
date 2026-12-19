// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks the <c>role</c> declarations of an application against each other, and the roles its policies require
/// against the declared roles.
/// </summary>
/// <remarks>
/// An application that declares no role says nothing about which roles exist, so the roles its policies require are
/// not checked. Once it declares one, every role a policy requires or a role carries is a declared role or a role
/// another system owns, written <c>prefix:name</c>.
/// </remarks>
internal static class RoleValidator
{
    /// <summary>
    /// Validates the roles of an application.
    /// </summary>
    /// <param name="application">The <see cref="ApplicationSyntax"/> to validate.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    internal static void Validate(ApplicationSyntax application, ParserContext context)
    {
        var roles = application.Roles.ToArray();
        if (roles.Length == 0) return;

        var declared = new Dictionary<string, RoleSyntax>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            if (!declared.TryAdd(role.Name, role))
            {
                context.Error(DiagnosticCodes.DuplicateRole, $"Duplicate role '{role.Name}' - declare each role once; role names compare case-sensitively", role.Location);
            }
        }

        foreach (var role in declared.Values)
        {
            ValidateCycle(role, declared, context);
            ValidateOperatorOnlyCarry(role, declared, context);
            foreach (var carried in role.Carries.Where(carried => IsUndeclared(carried.Role, declared)))
            {
                context.Warning(DiagnosticCodes.UndeclaredRole, $"Role '{role.Name}' carries role '{carried.Role}', which is not declared - declare it with 'role {carried.Role}', or name a role another system owns as 'prefix:name'", carried.Location);
            }
        }

        foreach (var policy in application.Policies)
        {
            foreach (var required in RequiredRoles(policy.Condition).Where(required => IsUndeclared(required.Role, declared)))
            {
                context.Warning(DiagnosticCodes.UndeclaredRole, $"Policy '{policy.Name}' requires role '{required.Role}', which is not declared - declare it with 'role {required.Role}', or name a role another system owns as 'prefix:name'", required.Location);
            }
        }
    }

    static bool IsUndeclared(string role, Dictionary<string, RoleSyntax> declared) => !declared.ContainsKey(role) && !RoleParser.IsExternal(role);

    static void ValidateCycle(RoleSyntax role, Dictionary<string, RoleSyntax> declared, ParserContext context)
    {
        if (CarriedPath(role.Name, name => name == role.Name, declared, new HashSet<string>(StringComparer.Ordinal)) is not { } path) return;
        var cycle = string.Join(" -> ", path.Prepend(role.Name));
        context.Error(DiagnosticCodes.RoleCarriesItself, $"Role '{role.Name}' carries itself ({cycle}) - a role cannot carry itself, directly or through the roles it carries", role.Location);
    }

    static void ValidateOperatorOnlyCarry(RoleSyntax role, Dictionary<string, RoleSyntax> declared, ParserContext context)
    {
        if (role.OperatorOnly) return;
        if (CarriedPath(role.Name, name => declared.TryGetValue(name, out var carried) && carried.OperatorOnly, declared, new HashSet<string>(StringComparer.Ordinal)) is not { } path) return;
        context.Error(DiagnosticCodes.AssignableRoleCarriesOperatorOnlyRole, $"Role '{role.Name}' carries operator-only role '{path[^1]}' - only an operator-only role may carry it, directly or indirectly", role.Location);
    }

    static List<string>? CarriedPath(string current, Func<string, bool> matches, Dictionary<string, RoleSyntax> declared, HashSet<string> visited)
    {
        if (!declared.TryGetValue(current, out var role) || !visited.Add(current)) return null;
        foreach (var carried in role.Carries.Select(carried => carried.Role).Distinct(StringComparer.Ordinal))
        {
            if (matches(carried)) return [carried];
            if (CarriedPath(carried, matches, declared, visited) is { } rest) return [carried, .. rest];
        }

        return null;
    }

    static IEnumerable<RoleConditionSyntax> RequiredRoles(PolicyConditionSyntax? condition) => condition switch
    {
        RoleConditionSyntax role => [role],
        NotPolicyConditionSyntax not => RequiredRoles(not.Operand),
        LogicalPolicyConditionSyntax logical => RequiredRoles(logical.Left).Concat(RequiredRoles(logical.Right)),
        _ => []
    };
}
