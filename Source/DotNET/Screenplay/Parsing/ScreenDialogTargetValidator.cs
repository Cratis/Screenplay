// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Validates screen dialog destinations and the open-time keys supplied by their openers.
/// </summary>
internal sealed class ScreenDialogTargetValidator(
    IReadOnlyList<ScopedScreen> screens,
    IReadOnlyList<(SliceSyntax Slice, DeclarationScope Scope)> slices,
    ConsistencyDeclarations declarations,
    ParserContext context)
{
    readonly Declaration[] _names = [.. screens.Select(entry => new Declaration(entry.Screen.Name, entry.Scope))];

    internal void ValidateFreeScreens()
    {
        foreach (var entry in screens.Where(entry => !entry.InSlice)) new Openers(this, entry.Scope).VisitScreen(entry.Screen);
    }

    internal void ValidateActions(IEnumerable<InteractionActionSyntax> actions, DeclarationScope scope)
    {
        var walker = new Openers(this, scope);
        foreach (var action in actions) walker.VisitInteractionAction(action);
    }

    internal void ValidateOpen(OpenScreenDialogActionSyntax action, DeclarationScope scope) =>
        Validate(action.Screen, action.Arguments.Select(argument => (argument.Name, argument.Location)), scope, action.Location);

    internal void ValidateToolbar(ScreenToolbarSyntax toolbar, DeclarationScope scope)
    {
        foreach (var item in toolbar.Items.Where(item => item.Kind == ToolbarItemKind.ScreenDialog))
        {
            Validate(item.Target, item.Parameters.Select(parameter => (parameter.Name, parameter.Location)), scope, item.Location);
        }
    }

    void Validate(string name, IEnumerable<(string Name, SourceLocation Location)> bindings, DeclarationScope scope, SourceLocation location)
    {
        var resolution = ReferenceResolver.Resolve(name, scope, _names);
        if (resolution.Resolved is not { } target)
        {
            context.Warning(DiagnosticCodes.UnknownDialogScreen, $"Dialog target '{name}' does not resolve to exactly one screen - name or qualify the target screen", location);
            return;
        }

        var entry = screens[Array.IndexOf(_names, target)];
        if (entry.Screen.Fits.Any() && !entry.Screen.Fits.Contains(ScreenFit.Dialog))
        {
            context.Error(DiagnosticCodes.DialogScreenNotFitted, $"Screen '{name}' does not fit dialog", location);
        }

        var dataKeys = ScreenplayValidator.AllDirectives(entry.Screen.Directives).OfType<ScreenDataSyntax>()
            .Where(data => data.By is not null).Select(data => (Key: data.By!, data.Query, entry.Scope));
        var keys = dataKeys.Concat(ProvisionKeys(entry, name, location)).ToLookup(source => source.Key, StringComparer.Ordinal);
        foreach (var group in keys.Where(group => group.Skip(1).Any()))
        {
            var queries = group.Select(source => ResolveQuery(source.Query, source.Scope))
                .OfType<QuerySyntax>().Where(query => query.By?.Name == group.Key)
                .Distinct<QuerySyntax>(ReferenceEqualityComparer.Instance);
            if (queries.Skip(1).Any())
            {
                context.Error(DiagnosticCodes.UnknownDialogScreenParameter, $"Dialog target '{name}' uses key '{group.Key}' for more than one query - each dialog key must identify one query argument", location);
            }
        }

        ValidateBindings(name, keys.Select(group => group.Key).ToHashSet(StringComparer.Ordinal), bindings, location);
    }

    IEnumerable<(string Key, string Query, DeclarationScope Scope)> ProvisionKeys(ScopedScreen target, string name, SourceLocation location)
    {
        foreach (var (provision, scope) in Provisions(target))
        {
            if (provision.By is not { } key) continue;
            if (ResolveQuery(provision.Query, scope) is { } query && query.ByParts.Any(part => part.Name == key))
            {
                context.Error(DiagnosticCodes.IncompleteReadModelKey, $"Dialog target '{name}' provides '{provision.Need}' using composite query key part '{key}' - a screen dialog needs a single query key", location);
            }

            yield return (key, provision.Query, scope);
        }
    }

    QuerySyntax? ResolveQuery(string name, DeclarationScope scope) =>
        declarations.Resolve(name, scope, slice => slice.Queries, query => query.Name)?.Node;

    IEnumerable<(ScreenProvisionSyntax Provision, DeclarationScope Scope)> Provisions(ScopedScreen target) => target.InSlice ? [] :
        from entry in slices
        from adoption in entry.Slice.UsedScreens
        let resolved = ReferenceResolver.Resolve(adoption.Screen, entry.Scope, _names).Resolved
        where resolved is { } declaration && ReferenceEquals(screens[Array.IndexOf(_names, declaration)].Screen, target.Screen)
        from provision in adoption.Provisions
        select (provision, entry.Scope);

    void ValidateBindings(string target, HashSet<string> required, IEnumerable<(string Name, SourceLocation Location)> bindings, SourceLocation location)
    {
        var bound = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, source) in bindings)
        {
            if (!required.Contains(name)) context.Error(DiagnosticCodes.UnknownDialogScreenParameter, $"Screen '{target}' is not keyed by '{name}'", source);
            else if (!bound.Add(name)) context.Error(DiagnosticCodes.UnknownDialogScreenParameter, $"Screen dialog parameter '{name}' is bound more than once", source);
        }

        foreach (var missing in required.Except(bound).Order(StringComparer.Ordinal))
        {
            context.Error(DiagnosticCodes.MissingDialogScreenParameter, $"Opening screen '{target}' as a dialog requires a binding for '{missing}'", location);
        }
    }

    sealed class Openers(ScreenDialogTargetValidator validator, DeclarationScope scope) : ScreenplaySyntaxWalker
    {
        public override void VisitOpenScreenDialogAction(OpenScreenDialogActionSyntax syntax) => validator.ValidateOpen(syntax, scope);

        public override void VisitScreenToolbar(ScreenToolbarSyntax syntax)
        {
            validator.ValidateToolbar(syntax, scope);
            base.VisitScreenToolbar(syntax);
        }
    }
}
