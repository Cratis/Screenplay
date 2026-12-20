// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Captures;

namespace Cratis.Screenplay.Parsing;

internal static partial class PublicEventUsageValidator
{
    static EventContract? Resolve(ApplicationSyntax application, (AuthoringProductionResolver Resolver, IReadOnlyList<string> Scope) site, (string Name, SyntaxNode Node, bool Output) reference, ParserContext context)
    {
        var (name, use, output) = reference;
        var resolution = site.Resolver.Resolve(name, site.Scope);
        if (resolution.Declaration?.Node is EventSyntax @event) return new EventContract(@event, @event.Visibility, @event.Origin);
        if (resolution.Kind == AuthoringProductionKind.Operation) return null;
        if (resolution.Kind == AuthoringProductionKind.Ambiguous)
        {
            context.Warning(DiagnosticCodes.AmbiguousReference, $"Ambiguous event reference '{name}'; qualify it with its owning module, feature and slice.", use.Location);
            return null;
        }
        var imports = application.Imports.Where(import => import.Name == name || import.QualifiedName == name).ToArray();
        if (imports is [var imported]) return ResolveImport(imported, site, (name, use), context);
        if (imports.Length > 1)
        {
            context.Warning(DiagnosticCodes.AmbiguousReference, $"Ambiguous imported event reference '{name}'; use its qualified name.", use.Location);
        }
        else if (ShouldReportUnknownEvent(use, output, context))
        {
            var candidates = site.Resolver.Declarations.Where(declaration => declaration.Kind == AuthoringProductionKind.Event)
                .Select(declaration => declaration.Name).Concat(application.Imports.Select(import => name.Contains('.', StringComparison.Ordinal) ? import.QualifiedName : import.Name));
            ReportUnknownEvent(name, use, candidates, context);
        }

        return null;
    }

    static EventContract? ResolveImport(ImportSyntax imported, (AuthoringProductionResolver Resolver, IReadOnlyList<string> Scope) site, (string Name, SyntaxNode Node) reference, ParserContext context)
    {
        var (name, use) = reference;
        var local = site.Resolver.Resolve(imported.QualifiedName, site.Scope);
        if (local.Declaration?.Node is EventSyntax importedEvent) return new EventContract(importedEvent, importedEvent.Visibility, importedEvent.Origin);
        if (local.Kind == AuthoringProductionKind.Ambiguous)
        {
            context.Warning(DiagnosticCodes.AmbiguousReference, $"Ambiguous imported event reference '{name}'; qualify its declaration.", use.Location);
            return null;
        }

        // An opaque legacy import has no event classification. Only explicit public metadata supplies one.
        return imported.Visibility == EventVisibility.Public ? new EventContract(imported, imported.Visibility, imported.Origin) : null;
    }

    static bool ShouldReportUnknownEvent(SyntaxNode use, bool output, ParserContext context) =>
        ((output && use is not CaptureAppendSyntax) || use is CaptureSourceSettingSyntax) &&
        !context.Diagnostics.Any(diagnostic => diagnostic.Code == DiagnosticCodes.UnknownEvent && diagnostic.Location == use.Location);

    static void ReportUnknownEvent(string name, SyntaxNode use, IEnumerable<string> candidates, ParserContext context)
    {
        var suggestion = NameSuggestions.Suffix(name, candidates);
        var message = $"Unknown event '{name}' - declare its contract before classifying its usage{(suggestion.Length == 0 ? "." : suggestion)}";
        if (use is CaptureSourceSettingSyntax && name.Contains('.'))
        {
            context.Error(DiagnosticCodes.UnknownEvent, message, use.Location);
        }
        else
        {
            context.Warning(DiagnosticCodes.UnknownEvent, message, use.Location);
        }
    }

    readonly record struct EventContract(SyntaxNode Node, EventVisibility Visibility, string? Origin)
    {
        internal bool IsPublic => Visibility == EventVisibility.Public;
        internal bool IsForeign => Origin is not null;
        internal bool IsLocalPrivate => !IsForeign && !IsPublic;
        internal bool IsLocalPublic => !IsForeign && IsPublic;
        internal bool IsForeignPublic => IsForeign && IsPublic;
        internal string? PublicOrigin => IsPublic && !string.IsNullOrWhiteSpace(Origin) ? Origin : null;
    }
}
