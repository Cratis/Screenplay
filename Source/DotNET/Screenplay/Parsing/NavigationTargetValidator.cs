// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Warns when a navigation supplies parameters but none feeds a known address key of the destination.
/// </summary>
internal sealed class NavigationTargetValidator(ScreenTargetKeys targets, ConsistencyDeclarations declarations, ParserContext context) : ScreenplaySyntaxWalker
{
    readonly Dictionary<ScreenSyntax, string[]> _keys = new(ReferenceEqualityComparer.Instance);
    DeclarationScope _scope = new([]);
    IEnumerable<BehaviorParameterSyntax> _behaviorParameters = [];

    public override void VisitModule(ModuleSyntax syntax) => Within(syntax.Name, () => base.VisitModule(syntax));

    public override void VisitFeature(FeatureSyntax syntax) => Within(syntax.Name, () => base.VisitFeature(syntax));

    public override void VisitSlice(SliceSyntax syntax) => Within(syntax.Name, () => base.VisitSlice(syntax));

    public override void VisitBehavior(BehaviorSyntax syntax)
    {
        var previous = _behaviorParameters;
        _behaviorParameters = syntax.Parameters;
        base.VisitBehavior(syntax);
        _behaviorParameters = previous;
    }

    public override void VisitScreenNavigate(ScreenNavigateSyntax syntax)
    {
        var names = syntax.Parameters.Select(parameter => parameter.Name);
        Check(syntax.Screen, syntax.By is { } by ? names.Prepend(by) : names, syntax.Location);
    }

    public override void VisitNavigateAction(NavigateActionSyntax syntax)
    {
        if (!_behaviorParameters.Any(parameter => parameter.Name == syntax.Screen))
        {
            Check(syntax.Screen, syntax.Arguments.Select(argument => argument.Name), syntax.Location);
        }
    }

    public override void VisitScreenToolbar(ScreenToolbarSyntax syntax)
    {
        foreach (var item in syntax.Items.Where(item => item.Kind == ToolbarItemKind.Navigate))
        {
            Check(item.Target, item.Parameters.Select(parameter => parameter.Name), item.Location);
        }
    }

    static string[] OrderedNames(IEnumerable<string> names) => [.. names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    static string Quote(IEnumerable<string> names) => string.Join(", ", names.Select(name => $"'{name}'"));

    void Within(string name, Action visit)
    {
        var previous = _scope;
        _scope = new([.. previous.Segments, name]);
        visit();
        _scope = previous;
    }

    void Check(string name, IEnumerable<string> names, SourceLocation location)
    {
        var supplied = OrderedNames(names);
        if (supplied.Length == 0 || targets.Resolve(name, _scope) is not { } target) return;
        if (!_keys.TryGetValue(target.Screen, out var keys))
        {
            keys = AddressKeys(target);
            _keys.Add(target.Screen, keys);
        }

        if (keys.Length == 0 || supplied.Intersect(keys, StringComparer.Ordinal).Any()) return;
        context.Warning(DiagnosticCodes.NavigationParameterMissesScreenKey, $"Navigation to '{name}' supplies {Quote(supplied)}, but the target screen is keyed by {Quote(keys)}", location);
    }

    string[] AddressKeys(ScopedScreen target)
    {
        var directives = ScreenplayValidator.AllDirectives(target.Screen.Directives).ToArray();
        if (directives.Any(directive => directive is ScreenTemplateReferenceSyntax or ScreenComponentSyntax)) return [];

        var sources = targets.Sources(target, directives).ToArray();
        if (directives.OfType<ScreenNeedSyntax>().Any(need => sources.Count(source => source.Need == need.Name) != 1)) return [];

        var keys = new List<string>();
        foreach (var source in sources)
        {
            if (targets.ResolveQuery(source.Query, source.Scope) is not { } query || HasNonAddressKey(query.Node, query.Scope)) return [];
            if (source.Key is { } key) keys.Add(key);
            else if (query.Node.By is not null || query.Node.Filters.Any()) return [];
        }

        return OrderedNames(keys);
    }

    bool HasNonAddressKey(QuerySyntax query, DeclarationScope scope) =>
        query.By?.Source is not null || query.ByParts.Any() ||
        (!query.ReturnType.IsCollection && declarations.ViewKey(query.ReturnType.Name, scope).Length > 1);
}
