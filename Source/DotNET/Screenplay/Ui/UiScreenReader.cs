// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Parsing;
using Cratis.Screenplay.Semantics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Ui;

/// <summary>
/// Reads one screen into the UI contract, walking its directives once for data, actions, navigation and regions.
/// </summary>
/// <param name="index">The model index.</param>
/// <param name="slice">The dotted path of the screen's slice.</param>
/// <param name="adoption">The <c>uses screen</c> that adopts the screen into the slice, when the screen is free; its provisions resolve the screen's needs.</param>
/// <param name="declaredAt">The dotted path of the module and feature a free screen is declared in; its own names resolve from there.</param>
internal sealed partial class UiScreenReader(UiModelIndex index, string slice, UsesScreenSyntax? adoption = null, string? declaredAt = null)
{
    readonly List<UiData> _data = [];
    readonly List<string> _dataTargets = [];
    readonly Dictionary<string, Dictionary<string, string>> _provisionMappings = new(StringComparer.Ordinal);
    readonly List<UiAction> _actions = [];
    readonly List<UiNavigation> _navigation = [];
    readonly Dictionary<string, List<UiField>> _fields = new(StringComparer.Ordinal);
    readonly UiSceneReader _scene = new();
    readonly Dictionary<string, UiExtensionNeed> _extensions = new(StringComparer.Ordinal);
    ILookup<string, QuerySyntax?> _tableQueries = null!;
    ScreenTitleSyntax? _title;
    string? _template;

    internal static IEnumerable<ScreenNeedSyntax> NeedsOf(ScreenSyntax screen) => ScreenAdoptionValidator.Needs(screen);

    /// <summary>
    /// Reads a screen.
    /// </summary>
    /// <param name="screen">The screen.</param>
    /// <returns>The screen in the contract.</returns>
    internal UiScreen Read(ScreenSyntax screen)
    {
        var directives = screen.Directives.Concat(screen.Contributions.SelectMany(contribution => contribution.Directives)).ToArray();
        _tableQueries = TableQueries(directives).ToLookup(source => source.Target, source => source.Query, StringComparer.Ordinal);
        var regions = Regions(directives, true);
        _title ??= UiScreenText.FirstTitle(screen.Directives);
        foreach (var outlet in screen.Outlets) _scene.Outlet(outlet, Button);
        var data = _data.Select((entry, position) => entry with { Fields = FieldsOf(_dataTargets[position], entry.ReadModel) }).ToArray();
        var layout = new UiLayout([.. screen.Fits.Select(fit => fit.ToString().ToLowerInvariant())], regions) { Template = _template };
        return new(screen.Name, slice, _title?.Text ?? screen.Name, data, _actions, _navigation, layout)
        {
            SliceId = index.SliceId(slice),
            TitleFrom = TitleBinding(screen),
            Description = screen.Description,
            Scene = _scene.Build(),
            Extensions = _extensions.Count == 0 ? null : [.. _extensions.Values]
        };
    }

    internal List<UiField> FieldsOf(string target, string readModel)
    {
        var fields = _fields.GetValueOrDefault(target) ?? _fields.GetValueOrDefault(readModel) ?? [];
        return _provisionMappings.TryGetValue(target, out var mappings)
            ? [.. fields.Select(field => mappings.TryGetValue(field.Property, out var path) ? field with { Property = path } : field)]
            : fields;
    }

    UiDataFilter[]? DataFilters(ScreenDataSyntax data, QuerySyntax? query)
    {
        var filters = data.Filters.OrderBy(filter => filter.Argument, StringComparer.Ordinal)
            .Select(filter => ScreenFilterLiteral.Bind(filter.Value) is { } value
                ? new UiDataFilter(filter.Argument, ScreenFilterLiteral.ToJson(Canonical(value, query?.Filters.FirstOrDefault(parameter => parameter.Name == filter.Argument))))
                : null)
            .OfType<UiDataFilter>().ToArray();
        return filters.Length == 0 ? null : filters;
    }

    // A short time of day takes the canonical spelling the executable model requires.
    SemanticValue Canonical(SemanticValue value, QueryParameterSyntax? parameter) =>
        parameter is not null && value is SemanticTextValue text && index.IsTime(parameter.Type) && SemanticTimeOfDay.TryCanonical(text.Value, out var time)
            ? SemanticValue.Text(time)
            : value;

    UiScreenTitleBinding? TitleBinding(ScreenSyntax screen)
    {
        var binding = _title?.Binding;
        if (binding is null || ScreenTitleBinding.Sources(screen, binding.Path) is not [var source]) return null;
        var found = DataQuery(source);
        var id = found is { } query ? index.Operation(query.Slice, query.Query.Name)?.Id.ToString() : null;
        return new(id ?? found?.Query.Name ?? source.Query, ScreenTitleBinding.Property(source, binding.Path));
    }

    List<UiRegion> Regions(IEnumerable<ScreenDirectiveSyntax> directives, bool top)
    {
        var regions = new List<UiRegion>();
        foreach (var directive in directives)
        {
            if (Region(directive, top) is { } region) regions.Add(region);
        }

        return regions;
    }

    UiRegion? Region(ScreenDirectiveSyntax directive, bool top)
    {
        switch (directive)
        {
            case ScreenTitleSyntax title:
                if (top) _title ??= title;
                return null;
            case ScreenDataSyntax data:
                Data(data);
                return null;
            case ScreenNeedSyntax need:
                Need(need);
                return null;
            case ScreenActionSyntax action:
                Action(action);
                return null;
            case ScreenGuardedActionSyntax guarded:
                Guarded(guarded);
                return null;
            case ScreenNavigateSyntax navigate:
                _navigation.Add(UiScreenText.Navigation(navigate, "link"));
                return null;
            case ScreenTemplateReferenceSyntax template:
                if (top) _template ??= template.Name;
                _scene.Template(template);
                return new("template", [.. template.Slots.Select(slot => Container("slot", slot.Name, slot.Directives))]) { Name = template.Name };
            case ScreenSlotSyntax slot:
                return Container("slot", slot.Name, slot.Directives);
            case ScreenSectionSyntax section:
                return Container("section", section.Name, section.Directives);
            case ScreenTableSyntax table:
                var tone = ToneForTable(table.Target);
                Fields(table.Target, table.Columns.Select(column => TableField(table.Target, column, tone)));
                if (table.RowClick is { } row) _navigation.Add(UiScreenText.Navigation(row, "row"));
                Behaviors(table.Behaviors, ScreenActionSubjectKind.Item);
                return new("list", []) { Shows = table.Target, Search = Search(table.Search), ToneField = tone?.ToneField };
            case ScreenBehaviorSyntax behavior:
                Behaviors([behavior.Behavior], null);
                return null;
            case ScreenSummarySyntax summary:
                Fields(summary.Target, summary.Fields.Select(field => new UiField(field.Property, field.Label)));
                return new("details", []) { Shows = summary.Target };
            case ScreenShowSyntax show:
                return new("embed", []) { Shows = show.Screen, Name = show.Element };
            case ScreenComponentSyntax component:
                var extension = index.Extensions.Component(component);
                _scene.Component(component, extension);
                if (extension is not null) _extensions.TryAdd(extension.System, index.Extensions.Need(extension.System)!);
                Behaviors(component.Behaviors, null);
                return new("component", [.. component.Slots.Select(slot => Container("slot", slot.Name, slot.Directives))]) { Name = component.Name };
            case ScreenToolbarSyntax toolbar:
                Toolbar(toolbar);
                return new("toolbar", []) { Name = toolbar.Name };
            default:
                return null;
        }
    }

    UiTableSearch? Search(ScreenTableSearchSyntax? search)
    {
        if (search is null) return null;
        if (index.ResolveQuery(declaredAt ?? slice, search.Query) is not { } resolved) return null;
        var matching = resolved.Query.Filters.FirstOrDefault(filter => filter.Name == search.Parameter)?.Matching;
        if (matching is null) return null;
        var fields = MatchingQueryFilterValidator.Comparisons(matching)
            .Select(comparison => comparison.Left).Distinct(StringComparer.Ordinal)
            .Where(path => !MatchingQueryFilterValidator.IsMembership(path, property => index.IsCollectionProperty(resolved.Query, property))).ToArray();
        return fields.Length == 0 ? null : new(resolved.Query.Name, search.Parameter, fields, search.Label);
    }

    UiRegion Container(string kind, string name, IEnumerable<ScreenDirectiveSyntax> directives)
    {
        var before = _actions.Count;
        var regions = Regions(directives, false);
        return new(kind, regions)
        {
            Name = name,
            Title = directives.OfType<ScreenTitleSyntax>().FirstOrDefault()?.Text,
            Actions = [.. _actions.Skip(before).Select(action => action.Command).Distinct(StringComparer.Ordinal)]
        };
    }

    void Data(ScreenDataSyntax data)
    {
        var found = DataQuery(data);
        var operation = found is { } query ? index.Operation(query.Slice, query.Query.Name) : null;
        var readModel = found?.Query.ReturnType.Name ?? data.Type.Name;
        _data.Add(new(found?.Query.Name ?? data.Query, readModel, found?.Query.ReturnType.IsCollection ?? data.Type.IsCollection, [])
        {
            By = data.By,
            Filters = DataFilters(data, found?.Query),
            Available = [.. data.Available],
            QueryId = operation?.Id.ToString(),
            Route = operation?.Route,
            Live = operation?.Live ?? false
        });
        _dataTargets.Add(data.Type.Name);
    }

    // A need is data the adopting slice provides: the provision names the query, and its mappings say which read model path
    // each field the screen reads comes from. A need nothing provides carries no data, so the contract never invents a source.
    void Need(ScreenNeedSyntax need)
    {
        var provision = adoption?.Provisions.FirstOrDefault(candidate => candidate.Need == need.Name);
        if (provision is null)
        {
            return;
        }

        var found = index.Query(slice, provision.Query);
        var operation = found is { } query ? index.Operation(query.Slice, query.Query.Name) : null;
        _data.Add(new(provision.Query, found?.Query.ReturnType.Name ?? need.Type.Name, found?.Query.ReturnType.IsCollection ?? need.Type.IsCollection, [])
        {
            By = provision.By,
            QueryId = operation?.Id.ToString(),
            Route = operation?.Route,
            Live = operation?.Live ?? false
        });
        _dataTargets.Add(need.Name);
        _provisionMappings[need.Name] = provision.Mappings.ToDictionary(mapping => mapping.Field, mapping => mapping.Path, StringComparer.Ordinal);
    }

    void Fields(string target, IEnumerable<UiField> fields)
    {
        if (!_fields.TryGetValue(target, out var known)) _fields[target] = known = [];
        known.AddRange(fields.Where(field => !known.Exists(existing => existing.Property == field.Property)));
    }
}
