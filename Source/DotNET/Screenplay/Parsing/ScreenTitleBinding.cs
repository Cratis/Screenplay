// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static class ScreenTitleBinding
{
    internal static ScreenDataSyntax[] Sources(ScreenSyntax screen, string path) =>
        [.. ScreenplayValidator.AllDirectives(screen.Directives).OfType<ScreenDataSyntax>().Where(source => path.StartsWith(source.Type.Name + ".", StringComparison.Ordinal))];

    internal static string Property(ScreenDataSyntax source, string path) => path[(source.Type.Name.Length + 1)..];

    internal static void Validate(IEnumerable<ScopedScreen> screens, ConsistencyDeclarations declarations, ParserContext context)
    {
        foreach (var entry in screens)
        {
            var directives = entry.Screen.Directives;
            var titles = ScreenplayValidator.AllDirectives(directives).OfType<ScreenTitleSyntax>();
            var effective = directives.Concat(entry.Screen.Contributions.SelectMany(contribution => contribution.Directives))
                .OfType<ScreenTitleSyntax>().FirstOrDefault() ?? titles.FirstOrDefault();
            foreach (var title in titles)
            {
                if (title.Binding is null) continue;
                if (!ReferenceEquals(title, effective))
                {
                    context.Error(DiagnosticCodes.TitleBindingNeedsSingleItem, "Only the title used as the screen heading can read from data", title.Location);
                    continue;
                }

                ValidateTitle(entry, title, declarations, context);
            }
        }
    }

    static void ValidateTitle(ScopedScreen entry, ScreenTitleSyntax title, ConsistencyDeclarations declarations, ParserContext context)
    {
        var screen = entry.Screen;
        var path = title.Binding!.Path;
        if (Sources(screen, path) is not [var source])
        {
            context.Error(DiagnosticCodes.TitleBindingSourceNotScreenData, $"Title binding '{path}' must name exactly one data source declared on screen '{screen.Name}'", title.Location);
            return;
        }

        var query = declarations.Resolve(source.Query, entry.Scope, slice => slice.Queries, query => query.Name)?.Node;
        var fields = declarations.ViewProperties(source.Type.Name, entry.Scope);
        var collection = source.Type.IsCollection || query?.ReturnType.IsCollection == true;
        foreach (var segment in Property(source, path).Split('.'))
        {
            if (collection) break;
            var property = declarations.Property(fields, segment, out _);
            if (property is null)
            {
                context.Error(DiagnosticCodes.TitleBindingUnknownProperty, $"Title binding '{path}' does not name a property of '{source.Type.Name}'", title.Location);
                return;
            }

            collection = property.Type.IsCollection;
            fields = declarations.TypeProperties(property.Type.Name);
        }

        if (collection) context.Error(DiagnosticCodes.TitleBindingNeedsSingleItem, $"Title binding '{path}' must read a single item, not a collection", title.Location);
    }
}
