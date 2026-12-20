// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks the <c>rehearsal</c> declarations of an application against each other, against the audiences and parts
/// their presets name and the policies their access names, and the rehearsals system settings name.
/// </summary>
internal static class RehearsalValidator
{
    /// <summary>
    /// Validates the rehearsals of an application.
    /// </summary>
    /// <param name="application">The <see cref="ApplicationSyntax"/> to validate.</param>
    /// <param name="context">The <see cref="ParserContext"/> to report diagnostics to.</param>
    internal static void Validate(ApplicationSyntax application, ParserContext context)
    {
        var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var audiences = application.Audiences.Select(audience => audience.Name).ToHashSet(StringComparer.Ordinal);
        var policies = application.Policies.GroupBy(policy => policy.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        foreach (var rehearsal in application.Rehearsals)
        {
            ValidateAccess(rehearsal, policies, context);
            if (!declared.Add(rehearsal.Name))
            {
                context.Error(DiagnosticCodes.DuplicateRehearsal, $"Duplicate rehearsal '{rehearsal.Name}' - declare each rehearsal once; rehearsal names compare ignoring case", rehearsal.Location);
            }

            foreach (var grant in rehearsal.Grants.Where(grant => !audiences.Contains(grant.Audience)))
            {
                context.Error(DiagnosticCodes.UnknownRehearsalAudience, $"Rehearsal '{rehearsal.Name}' grants audience '{grant.Audience}', which is not declared - declare it with 'audience {grant.Audience}'", grant.Location);
            }

            foreach (var suspension in rehearsal.Suspends.Where(suspension => !RehearsalParts.Exists(application, suspension.Path)))
            {
                context.Error(DiagnosticCodes.UnknownRehearsalPart, $"Rehearsal '{rehearsal.Name}' suspends '{suspension.Path}', which names no module, feature or slice - write the path as Module, Module/Feature or Module/Feature/Slice", suspension.Location);
            }
        }

        ValidateSettings(application, declared, context);
    }

    static void ValidateAccess(RehearsalSyntax rehearsal, Dictionary<string, PolicySyntax> policies, ParserContext context)
    {
        if (!rehearsal.Available.Any() && rehearsal.Authorize is null)
        {
            context.Add(new(
                DiagnosticSeverity.Information,
                DiagnosticCodes.RehearsalNotSelectable,
                $"Rehearsal '{rehearsal.Name}' declares neither 'available' nor 'authorize', so nobody may select it outside Development - add 'available for <Audience>' or 'authorize <Policy>'",
                rehearsal.Location));
        }

        ValidatePolicy(rehearsal.Name, rehearsal.Authorize, policies, context);
        ValidatePolicy(rehearsal.Name, rehearsal.Overrides?.Authorize, policies, context);
    }

    static void ValidatePolicy(string rehearsal, AuthorizeSyntax? authorize, Dictionary<string, PolicySyntax> policies, ParserContext context)
    {
        foreach (var reference in authorize?.References() ?? [])
        {
            if (!policies.TryGetValue(reference.Name, out var policy))
            {
                context.Error(DiagnosticCodes.UnknownRehearsalPolicy, $"Rehearsal '{rehearsal}' authorizes with policy '{reference.Name}', which is not declared - declare it with 'policy {reference.Name}'", reference.Location);
            }
            else if (DeclaresInputsOrReads(policy))
            {
                context.Error(DiagnosticCodes.RehearsalPolicyRequiresArtifact, $"Rehearsal '{rehearsal}' authorizes with policy '{reference.Name}', which declares inputs or reads that only a command or query can supply - name a policy over the caller alone", reference.Location);
            }
            else if (RequiresCommandOrQuery(policy.Condition))
            {
                context.Error(DiagnosticCodes.RehearsalPolicyRequiresCommandOrQuery, $"Rehearsal '{rehearsal}' authorizes with policy '{reference.Name}', whose condition needs a subject, artifact or recorded state that only a command or query can supply - name a policy over the caller alone", reference.Location);
            }
        }
    }

    static bool DeclaresInputsOrReads(PolicySyntax policy) => policy.Inputs?.Any() == true || policy.Reads?.Any() == true;

    static bool RequiresCommandOrQuery(PolicyConditionSyntax? condition) => condition switch
    {
        ClaimConditionSyntax { MatchesSubject: true } or ClaimConditionSyntax { Matches: PathExpressionSyntax } or StateConditionSyntax => true,
        NotPolicyConditionSyntax not => RequiresCommandOrQuery(not.Operand),
        LogicalPolicyConditionSyntax logical => RequiresCommandOrQuery(logical.Left) || RequiresCommandOrQuery(logical.Right),
        _ => false
    };

    static void ValidateSettings(ApplicationSyntax application, HashSet<string> declared, ParserContext context)
    {
        foreach (var system in application.Systems)
        {
            foreach (var setting in system.Settings.Where(setting => setting.Rehearsal is not null && !declared.Contains(setting.Rehearsal)))
            {
                context.Error(DiagnosticCodes.UnknownRehearsal, $"System '{system.Name}' setting '{setting.Name}' is given a value in rehearsal '{setting.Rehearsal}', which is not declared - declare it with 'rehearsal {setting.Rehearsal}'", setting.Location);
            }
        }
    }
}
