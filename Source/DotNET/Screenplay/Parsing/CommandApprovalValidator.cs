// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>Checks that each operation approval names a role-based approver.</summary>
internal static class CommandApprovalValidator
{
    internal static void Validate(ApplicationSyntax application, IEnumerable<SliceSyntax> slices, ParserContext context)
    {
        foreach (var command in slices.SelectMany(slice => slice.Commands))
        {
            if (command.Approve is not { } approval) continue;
            var (persona, policy) = PersonaOrPolicyReference.Resolve(application, approval.By);
            if (persona is null && policy is null)
            {
                context.Error(DiagnosticCodes.UnknownCommandApprover, $"Command '{command.Name}' names approver '{approval.By}', which is not a declared policy or persona.", approval.Location);
            }
            else if (!RequiresRole(application, persona, policy))
            {
                context.Error(DiagnosticCodes.CommandApproverRequiresRole, $"Approver '{approval.By}' of command '{command.Name}' must name one policy requiring a role or one persona with such a policy.", approval.Location);
            }
        }
    }

    static bool RequiresRole(ApplicationSyntax application, PersonaSyntax? persona, PolicySyntax? policy) => (persona, policy) switch
    {
        (null, { Condition: RoleConditionSyntax }) => true,
        (not null, null) => application.Policies.Any(candidate => candidate.Condition is RoleConditionSyntax && persona.Policies.Contains(candidate.Name, StringComparer.Ordinal)),
        _ => false
    };
}
