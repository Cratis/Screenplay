// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Resolves a screen destination and the queries that supply its data, including adoption-time provisions.
/// </summary>
internal sealed class ScreenTargetKeys(
    IReadOnlyList<ScopedScreen> screens,
    IReadOnlyList<(SliceSyntax Slice, DeclarationScope Scope)> slices,
    ConsistencyDeclarations declarations)
{
    readonly Declaration[] _names = [.. screens.Select(entry => new Declaration(entry.Screen.Name, entry.Scope))];

    internal ScopedScreen? Resolve(string name, DeclarationScope scope) =>
        ReferenceResolver.Resolve(name, scope, _names).Resolved is { } target ? screens[Array.IndexOf(_names, target)] : null;

    internal IEnumerable<(string? Key, string Query, DeclarationScope Scope, string? Need)> Sources(ScopedScreen target, IEnumerable<ScreenDirectiveSyntax> directives) =>
        directives.OfType<ScreenDataSyntax>().Select(data => (data.By, data.Query, target.Scope, (string?)null))
            .Concat(Provisions(target).Select(entry => (entry.Provision.By, entry.Provision.Query, entry.Scope, (string?)entry.Provision.Need)));

    internal (QuerySyntax Node, DeclarationScope Scope)? ResolveQuery(string name, DeclarationScope scope) =>
        declarations.Resolve(name, scope, slice => slice.Queries, query => query.Name);

    IEnumerable<(ScreenProvisionSyntax Provision, DeclarationScope Scope)> Provisions(ScopedScreen target) => target.InSlice ? [] :
        from entry in slices
        from adoption in entry.Slice.UsedScreens
        where ReferenceEquals(Resolve(adoption.Screen, entry.Scope)?.Screen, target.Screen)
        from provision in adoption.Provisions
        select (provision, entry.Scope);
}
