// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks the <c>rehearsal</c> declarations of an application against each other and against the audiences and parts
/// their presets name, and the rehearsals system settings name.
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
        foreach (var rehearsal in application.Rehearsals)
        {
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

        foreach (var system in application.Systems)
        {
            foreach (var setting in system.Settings.Where(setting => setting.Rehearsal is not null && !declared.Contains(setting.Rehearsal)))
            {
                context.Error(DiagnosticCodes.UnknownRehearsal, $"System '{system.Name}' setting '{setting.Name}' is given a value in rehearsal '{setting.Rehearsal}', which is not declared - declare it with 'rehearsal {setting.Rehearsal}'", setting.Location);
            }
        }
    }
}
