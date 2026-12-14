// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>Validates group declarations and the groups required by application policies.</summary>
internal static class GroupValidator
{
    /// <summary>Reports duplicate group names and required groups that have not been declared.</summary>
    /// <param name="application">The application to validate.</param>
    /// <param name="context">The parser context to report diagnostics to.</param>
    internal static void Validate(ApplicationSyntax application, ParserContext context)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in application.Groups)
        {
            if (!declared.Add(group.Name))
            {
                context.Error(DiagnosticCodes.DuplicateGroup, $"Duplicate group '{group.Name}' - declare each group once; group names compare case-sensitively", group.Location);
            }
        }

        foreach (var policy in application.Policies)
        {
            foreach (var required in RequiredGroups(policy.Condition).Where(required => !declared.Contains(required.Group) && !RoleParser.IsExternal(required.Group)))
            {
                context.Error(DiagnosticCodes.UndeclaredGroup, $"Policy '{policy.Name}' requires group '{required.Group}', which is not declared - declare it with 'group {required.Group}', or name a group another system owns as 'prefix:name'", required.Location);
            }
        }
    }

    static IEnumerable<GroupConditionSyntax> RequiredGroups(PolicyConditionSyntax? condition) => condition switch
    {
        GroupConditionSyntax group => [group],
        NotPolicyConditionSyntax not => RequiredGroups(not.Operand),
        LogicalPolicyConditionSyntax logical => RequiredGroups(logical.Left).Concat(RequiredGroups(logical.Right)),
        _ => []
    };
}
