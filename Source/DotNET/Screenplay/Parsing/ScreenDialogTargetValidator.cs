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
    ScreenTargetKeys targetKeys,
    ParserContext context)
{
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

    internal void ValidateOpenTemplate(OpenDialogActionSyntax action) =>
        WarnUnexportedParameters(action.DialogTemplate, action.Arguments.Select(argument => (argument.Name, argument.Location)));

    internal void ValidateToolbar(ScreenToolbarSyntax toolbar, DeclarationScope scope)
    {
        foreach (var item in toolbar.Items)
        {
            if (item.Kind == ToolbarItemKind.Dialog) WarnUnexportedParameters(item.Target, item.Parameters.Select(parameter => (parameter.Name, parameter.Location)));
            if (item.Kind != ToolbarItemKind.ScreenDialog) continue;
            Validate(item.Target, item.Parameters.Select(parameter => (parameter.Name, parameter.Location)), scope, item.Location);
        }
    }

    void WarnUnexportedParameters(string template, IEnumerable<(string Name, SourceLocation Location)> parameters)
    {
        foreach (var (name, location) in parameters)
        {
            context.Warning(DiagnosticCodes.DialogTemplateParameterNotExported, $"Parameter '{name}' is left out of the UI contract - dialog template '{template}' declares no key that receives it", location);
        }
    }

    void Validate(string name, IEnumerable<(string Name, SourceLocation Location)> bindings, DeclarationScope scope, SourceLocation location)
    {
        if (targetKeys.Resolve(name, scope) is not { } entry)
        {
            context.Warning(DiagnosticCodes.UnknownDialogScreen, $"Dialog target '{name}' does not resolve to exactly one screen - name or qualify the target screen", location);
            return;
        }

        if (entry.Screen.Fits.Any() && !entry.Screen.Fits.Contains(ScreenFit.Dialog))
        {
            context.Error(DiagnosticCodes.DialogScreenNotFitted, $"Screen '{name}' does not fit dialog", location);
        }

        var keys = Keys(entry, name, location).ToLookup(source => source.Key, StringComparer.Ordinal);
        foreach (var group in keys.Where(group => group.Skip(1).Any()))
        {
            var queries = group.Select(source => targetKeys.ResolveQuery(source.Query, source.Scope)?.Node)
                .OfType<QuerySyntax>().Where(query => query.By?.Name == group.Key)
                .Distinct<QuerySyntax>(ReferenceEqualityComparer.Instance);
            if (queries.Skip(1).Any())
            {
                context.Error(DiagnosticCodes.UnknownDialogScreenParameter, $"Dialog target '{name}' uses key '{group.Key}' for more than one query - each dialog key must identify one query argument", location);
            }
        }

        ValidateBindings(name, keys.Select(group => group.Key).ToHashSet(StringComparer.Ordinal), bindings, location);
    }

    IEnumerable<(string Key, string Query, DeclarationScope Scope)> Keys(ScopedScreen target, string name, SourceLocation location)
    {
        var directives = ScreenplayValidator.AllDirectives(target.Screen.Directives);
        foreach (var (key, query, scope, need) in targetKeys.Sources(target, directives))
        {
            if (key is null) continue;
            if (need is not null && IsCompositeKeyPart(query, scope, key))
            {
                context.Error(DiagnosticCodes.IncompleteReadModelKey, $"Dialog target '{name}' provides '{need}' using composite query key part '{key}' - a screen dialog needs a single query key", location);
            }

            yield return (key, query, scope);
        }
    }

    bool IsCompositeKeyPart(string query, DeclarationScope scope, string key) =>
        targetKeys.ResolveQuery(query, scope)?.Node.ByParts.Any(part => part.Name == key) == true;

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
        public override void VisitOpenDialogAction(OpenDialogActionSyntax syntax) => validator.ValidateOpenTemplate(syntax);

        public override void VisitOpenScreenDialogAction(OpenScreenDialogActionSyntax syntax) => validator.ValidateOpen(syntax, scope);

        public override void VisitScreenToolbar(ScreenToolbarSyntax syntax)
        {
            validator.ValidateToolbar(syntax, scope);
            base.VisitScreenToolbar(syntax);
        }
    }
}
