// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Screenplay.Parsing;

/// <summary>
/// Resolves the declarations whose shapes are known to syntax-level consistency checks.
/// </summary>
/// <param name="application">The complete application.</param>
/// <param name="slices">The slices and their declaration scopes.</param>
internal sealed class ConsistencyDeclarations(ApplicationSyntax application, IReadOnlyList<(SliceSyntax Slice, DeclarationScope Scope)> slices)
{
    readonly ILookup<string, (EventSyntax Node, Declaration Declaration)> _eventsByName = slices.SelectMany(entry =>
        EventDeclarations.In(entry.Slice).GroupBy(@event => @event.Name, StringComparer.Ordinal)
            .Select(group => (Node: group.OrderByDescending(@event => @event.Generation).First(), Declaration: new Declaration(group.Key, entry.Scope))))
        .ToLookup(entry => entry.Declaration.Name, StringComparer.Ordinal);
    readonly ILookup<string, ImportSyntax> _importsByName = application.Imports.ToLookup(import => import.Name, StringComparer.Ordinal);
    readonly HashSet<string> _declaredNames = slices.SelectMany(entry => EventDeclarations.In(entry.Slice).Select(@event => @event.Name)
        .Concat(entry.Slice.Commands.Select(command => command.Name)).Concat(ViewNames(entry.Slice)))
        .Concat(application.Concepts.Select(concept => concept.Name)).Concat((application.Types ?? []).Select(type => type.Name))
        .ToHashSet(StringComparer.Ordinal);
    readonly Dictionary<(string Name, DeclarationScope Scope), EventSyntax?> _resolvedEvents = [];
    readonly HashSet<string> _primitives = PrimitiveNames.In(application).ToHashSet(StringComparer.Ordinal);
    readonly ILookup<string, TypeSyntax> _typesByName = (application.Types ?? []).ToLookup(type => type.Name, StringComparer.Ordinal);
    readonly HashSet<string> _knownTypes = PrimitiveNames.In(application).Concat(application.Concepts.Select(concept => concept.Name))
        .Concat((application.Types ?? []).Select(type => type.Name)).ToHashSet(StringComparer.Ordinal);
    readonly HashSet<string> _scalarTypes = PrimitiveNames.In(application).Concat(application.Concepts.Select(concept => concept.Name)
        .Except((application.Types ?? []).Select(type => type.Name), StringComparer.Ordinal)).ToHashSet(StringComparer.Ordinal);
    readonly ILookup<string, (ReadModelSyntax Node, Declaration Declaration)> _viewsByName = slices.SelectMany(entry => (entry.Slice.ReadModels ?? [])
        .Select(node => (Node: node, Declaration: new Declaration(node.Name, entry.Scope)))).ToLookup(entry => entry.Node.Name, StringComparer.Ordinal);
    readonly Dictionary<(string Name, DeclarationScope Scope), IEnumerable<PropertySyntax>?> _resolvedViewProperties = [];
    readonly Dictionary<(string Name, DeclarationScope Scope), PropertySyntax[]> _resolvedViewKeys = [];
    readonly Dictionary<(string Name, DeclarationScope Scope), Declaration?> _resolvedViews = [];
    List<Declaration>? _viewDeclarations;

    /// <summary>
    /// Gets the scoped slices.
    /// </summary>
    public IReadOnlyList<(SliceSyntax Slice, DeclarationScope Scope)> Slices => slices;

    internal AuthoringProductionResolver Productions { get; } = new(application);

    internal IEnumerable<PropertySyntax>? ShapeProperties(TypeRefSyntax type) => application.Shapes.FirstOrDefault(shape => shape.Name == type.Name)?.Properties;

    /// <summary>
    /// Resolves one declaration without guessing between ambiguous candidates.
    /// </summary>
    /// <typeparam name="T">The declaration syntax.</typeparam>
    /// <param name="name">The referenced name.</param>
    /// <param name="scope">The referring scope.</param>
    /// <param name="select">The declarations in a slice.</param>
    /// <param name="nameOf">The name of a declaration.</param>
    /// <returns>The resolved node and its own scope, or null.</returns>
    public (T Node, DeclarationScope Scope)? Resolve<T>(string name, DeclarationScope scope, Func<SliceSyntax, IEnumerable<T>> select, Func<T, string> nameOf)
    {
        var entries = slices.SelectMany(entry => select(entry.Slice).Select(node => (Node: node, Declaration: new Declaration(nameOf(node), entry.Scope)))).ToList();
        var resolution = ResolveDeclaration(name, scope, [.. entries.Select(entry => entry.Declaration)]);
        if (resolution.Resolved is not { } resolved)
        {
            return null;
        }

        var match = entries.First(entry => entry.Declaration == resolved);
        return (match.Node, match.Declaration.Scope);
    }

    /// <summary>
    /// Resolves an event in the caller's scope.
    /// </summary>
    /// <param name="name">The event name.</param>
    /// <param name="scope">The referring scope.</param>
    /// <returns>The declared event, or null for an unknown or ambiguous shape.</returns>
    public EventSyntax? Event(string name, DeclarationScope scope)
    {
        if (_resolvedEvents.TryGetValue((name, scope), out var cached))
        {
            return cached;
        }

        var entries = EventCandidates(name);
        var resolution = ReferenceResolver.Resolve(name, scope, [.. entries.Select(entry => entry.Declaration)]);
        if (resolution.IsUnresolved)
        {
            var imports = _importsByName[name].ToArray();
            if (imports.Length == 1)
            {
                entries = EventCandidates(imports[0].QualifiedName);
                resolution = ReferenceResolver.Resolve(imports[0].QualifiedName, scope, [.. entries.Select(entry => entry.Declaration)]);
            }
        }

        var result = resolution.Resolved is { } resolved ? entries.First(entry => entry.Declaration == resolved).Node : null;
        _resolvedEvents[(name, scope)] = result;

        return result;
    }

    /// <summary>
    /// Resolves a view identity, including projection aliases and variant names.
    /// </summary>
    /// <param name="name">The view name.</param>
    /// <param name="scope">The referring scope.</param>
    /// <returns>The resolved declaration, or null.</returns>
    public Declaration? View(string name, DeclarationScope scope)
    {
        if (_resolvedViews.TryGetValue((name, scope), out var cached)) return cached;
        _viewDeclarations ??= [.. slices.SelectMany(entry => ViewNames(entry.Slice).Distinct(StringComparer.Ordinal)
            .Select(view => new Declaration(view, entry.Scope)))];
        var view = ResolveDeclaration(name, scope, _viewDeclarations).Resolved;
        _resolvedViews[(name, scope)] = view;

        return view;
    }

    /// <summary>
    /// Gets whether the application itself declares something an import could stand in for under a name - an
    /// event, a command, a read model, a concept or a type.
    /// </summary>
    /// <param name="name">The short name.</param>
    /// <returns>Whether any such declaration carries the name.</returns>
    public bool Declares(string name) => _declaredNames.Contains(name);

    /// <summary>
    /// Resolves the explicitly declared shape of a read model.
    /// </summary>
    /// <param name="name">The read model name.</param>
    /// <param name="scope">The referring scope.</param>
    /// <returns>The properties, or null when the shape is unknown.</returns>
    public IEnumerable<PropertySyntax>? ViewProperties(string name, DeclarationScope scope)
    {
        if (_resolvedViewProperties.TryGetValue((name, scope), out var cached)) return cached;
        var entries = _viewsByName[name.Split('.').LastOrDefault() ?? string.Empty].ToArray();
        var resolution = ReferenceResolver.Resolve(name, scope, [.. entries.Select(entry => entry.Declaration)]);
        if (resolution.IsUnresolved && _importsByName[name].ToArray() is [var imported])
        {
            entries = [.. _viewsByName[imported.QualifiedName.Split('.').LastOrDefault() ?? string.Empty]];
            resolution = ReferenceResolver.Resolve(imported.QualifiedName, scope, [.. entries.Select(entry => entry.Declaration)]);
        }
        var properties = resolution.Resolved is { } resolved ? entries.First(entry => ReferenceEquals(entry.Declaration, resolved)).Node.Properties : null;
        _resolvedViewProperties[(name, scope)] = properties;

        return properties;
    }

    /// <summary>
    /// Resolves a view's declared key, or its unique single-instance query key shape.
    /// </summary>
    /// <param name="name">The read model name.</param>
    /// <param name="scope">The referring scope.</param>
    /// <returns>Key properties in authored order, or an empty list for an unknown identity.</returns>
    public PropertySyntax[] ViewKey(string name, DeclarationScope scope)
    {
        if (!_resolvedViewKeys.TryGetValue((name, scope), out var key))
        {
            key = ResolveViewKey(name, scope);
            _resolvedViewKeys[(name, scope)] = key;
        }

        return key;
    }

    /// <summary>
    /// Resolves a composite type's properties.
    /// </summary>
    /// <param name="name">The type name.</param>
    /// <returns>The properties, or null for an unknown or ambiguous type.</returns>
    public IEnumerable<PropertySyntax>? TypeProperties(string name)
    {
        return _typesByName[name].ToArray() is [var type] ? type.Properties : null;
    }

    /// <summary>
    /// Resolves a property's own type, following declared composite paths.
    /// </summary>
    /// <remarks>
    /// A path that continues past a primitive, concept or enum field is provably absent - a concept wraps exactly
    /// one value, so there is nothing below it to name. A path through an undeclared, imported or ambiguous type
    /// stays unknown. A collection or optional composite field is addressed element-wise: <c>rows.note</c> names
    /// the <c>note</c> of each <c>Row</c> in <c>rows Row[]</c>.
    /// </remarks>
    /// <param name="properties">The containing declaration's properties.</param>
    /// <param name="path">The property path.</param>
    /// <param name="missing">Whether the path is provably absent rather than unknown.</param>
    /// <returns>The property if it can be resolved.</returns>
    public PropertySyntax? Property(IEnumerable<PropertySyntax>? properties, string path, out bool missing)
    {
        missing = false;
        var segments = path.Split('.');
        for (var index = 0; index < segments.Length; index++)
        {
            if (properties is null)
            {
                return null;
            }

            var matches = properties.Where(property => property.Name == segments[index]).ToList();
            if (matches.Count != 1)
            {
                missing = matches.Count == 0;
                return null;
            }

            var property = matches[0];
            if (index == segments.Length - 1)
            {
                return property;
            }

            if (IsScalar(property.Type.Name))
            {
                missing = true;
                return null;
            }

            properties = TypeProperties(property.Type.Name);
        }

        return null;
    }

    /// <summary>
    /// Resolves the enum concept of a field from that field's declaration.
    /// </summary>
    /// <param name="type">The field's type.</param>
    /// <returns>The enum, or null.</returns>
    public ConceptSyntax? Enumeration(TypeRefSyntax type)
    {
        var matches = application.Concepts.Where(concept => concept.Name == type.Name && concept.IsEnum).ToList();
        return !type.IsCollection && matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>
    /// Compares nominal types when both are known, never equating distinct concepts by their primitive.
    /// </summary>
    /// <param name="source">The supplied type.</param>
    /// <param name="target">The accepted type.</param>
    /// <returns>Compatibility, or null when either type is unknown.</returns>
    public bool? Compatible(TypeRefSyntax source, TypeRefSyntax target)
    {
        if (!_knownTypes.Contains(source.Name) || !_knownTypes.Contains(target.Name))
        {
            return null;
        }

        return source.Name == target.Name && source.IsCollection == target.IsCollection && (!source.IsOptional || target.IsOptional);
    }

    internal ReferenceResolver.Resolution ResolveAuthoringDeclaration(string name, DeclarationScope scope, IReadOnlyList<Declaration> declarations) => ResolveDeclaration(name, scope, declarations);

    internal bool IsPrimitive(string type) => _primitives.Contains(type);

    // A concept wraps exactly one primitive, so nothing sits below a primitive, a concept or an enum. A name that
    // is also a composite type is ambiguous and stays unknown.
    internal bool IsScalar(string type) => _scalarTypes.Contains(type);

    static string[] QueryKeyNames(QuerySyntax query) => query.By is { } by ? [by.Name] : [.. query.ByParts.Select(part => part.Name)];

    static IEnumerable<string> ViewNames(SliceSyntax slice) =>
        (slice.ReadModels ?? []).Select(model => model.Name)
            .Concat((slice.Reducers ?? []).Select(reducer => reducer.ReadModel))
            .Concat(slice.Projections.SelectMany(projection => projection.Blocks.OfType<ProjectionVariantSyntax>().Any()
                ? projection.Blocks.OfType<ProjectionVariantSyntax>().Select(variant => variant.Name)
                : [projection.ReadModel ?? projection.Name]));

    PropertySyntax[] ResolveViewKey(string name, DeclarationScope scope)
    {
        var properties = ViewProperties(name, scope)?.ToArray() ?? [];
        var declared = properties.Where(property => property.IsKey).ToArray();
        if (declared.Length > 0) return declared;
        var view = View(name, scope);
        if (view is null) return [];
        var shapes = slices.SelectMany(entry => entry.Slice.Queries
            .Where(query => !query.ReturnType.IsCollection && View(query.ReturnType.Name, entry.Scope) == view)
            .Select(QueryKeyNames))
            .Where(shape => shape.Length > 0).ToArray();
        if (shapes.Length == 0 || shapes.Any(shape => !shape.ToHashSet(StringComparer.Ordinal).SetEquals(shapes[0]))) return [];
        var key = shapes[0].Select(name => properties.Where(property => property.Name == name).ToArray() is [var property] ? property : null).ToArray();

        return key.All(property => property is not null) ? [.. key.OfType<PropertySyntax>()] : [];
    }

    (EventSyntax Node, Declaration Declaration)[] EventCandidates(string reference) =>
        [.. _eventsByName[reference.Split('.', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty]];

    ReferenceResolver.Resolution ResolveDeclaration(string name, DeclarationScope scope, IReadOnlyList<Declaration> declarations)
    {
        // A declaration of this application is the declaration whether or not an import also names it - an
        // import that repeats a declared name has no effect and is reported on its own, so it must never
        // change what the checks see. Only a name nothing here declares falls to the imports.
        var resolution = ReferenceResolver.Resolve(name, scope, declarations);
        if (!resolution.IsUnresolved)
        {
            return resolution;
        }

        var imports = application.Imports.Where(import => import.Name == name).ToList();
        return imports.Count == 1 ? ReferenceResolver.Resolve(imports[0].QualifiedName, scope, declarations) : new(null, []);
    }
}
