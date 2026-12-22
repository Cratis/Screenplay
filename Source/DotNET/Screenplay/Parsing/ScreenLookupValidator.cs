// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Checks the authored names used to feed screen data and form population queries.
/// </summary>
internal sealed class ScreenLookupValidator(ConsistencyDeclarations declarations, ScreenTargetKeys targets, ParserContext context)
{
    internal static void Validate(ApplicationSyntax application, IReadOnlyList<ScopedScreen> screens, ConsistencyDeclarations declarations, ScreenTargetKeys targets, ParserContext context)
    {
        var checks = new ScreenLookupValidator(declarations, targets, context);
        foreach (var (screen, scope, _) in screens)
        {
            foreach (var data in ScreenplayValidator.AllDirectives(screen.Directives).OfType<ScreenDataSyntax>())
            {
                checks.Check(data.Query, data.By, data.Location, scope);
            }
        }

        foreach (var module in application.Modules)
        {
            var scope = new DeclarationScope([module.Name]);
            foreach (var populate in (module.Forms ?? []).Select(form => form.Populate).OfType<FormPopulateViaQuerySyntax>())
            {
                checks.Check(populate.Query, populate.By, populate.Location, scope);
            }
        }
    }

    void Check(string name, string? by, SourceLocation location, DeclarationScope scope)
    {
        if (by is null || targets.ResolveQuery(name, scope) is not { } resolved) return;
        var (query, queryScope) = resolved;
        if (query.ByParts.Any() || query.By?.Name == by || query.Filters.Any(filter => filter.Name == by)) return;
        if (query.Performer is not null && query.By is null && !query.Filters.Any()) return;

        var key = declarations.ViewProperties(query.ReturnType.Name, queryScope)?.Where(property => property.IsKey).ToArray();
        if (key is not [var property] || property.Name == by || context.Diagnostics.Any(diagnostic => diagnostic.Location == location)) return;

        context.Warning(DiagnosticCodes.UnknownScreenLookupParameter, $"Lookup by '{by}' does not name an argument of query '{name}' or a key property of '{query.ReturnType.Name}' - use a query parameter or the read-model key", location);
    }
}
