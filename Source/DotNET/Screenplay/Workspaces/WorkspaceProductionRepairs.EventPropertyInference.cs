// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Workspaces;

internal static partial class WorkspaceProductionRepairs
{
    static PropertySyntax[]? Infer(WorkspaceSyntaxIndex index, CommandSyntax command, ProducesSyntax produces)
    {
        var properties = new List<PropertySyntax>();
        foreach (var mapping in produces.Mappings)
        {
            if (InferProperty(index, command, mapping, properties) is not { } property) return null;
            properties.Add(property);
        }

        return [.. properties];
    }

    static PropertySyntax? InferProperty(WorkspaceSyntaxIndex index, CommandSyntax command, PropertyMappingSyntax mapping, List<PropertySyntax> properties)
    {
        if (mapping.Property.Contains('.', StringComparison.Ordinal) || properties.Exists(property => property.Name == mapping.Property)) return null;
        var type = MappingType(index, command, mapping);
        return type is not null && KnownType(index, type.Name) ? new(mapping.Property, type, mapping.Location) : null;
    }

    static TypeRefSyntax? MappingType(WorkspaceSyntaxIndex index, CommandSyntax command, PropertyMappingSyntax mapping) =>
        mapping.Source switch
        {
            ContextExpressionSyntax { Path: "occurred" } => new TypeRefSyntax("DateTime", false, false, mapping.Location),
            PathExpressionSyntax path => Resolve(index, command.Properties, path.Path),
            _ => null
        };

    static TypeRefSyntax? Resolve(WorkspaceSyntaxIndex index, IEnumerable<PropertySyntax> properties, string path)
    {
        var segments = path.Split('.');
        foreach (var segment in segments.SkipLast(1))
        {
            var type = UniquePropertyType(properties, segment);
            if (type is null || NestedType(index, type) is not { } nested) return null;
            properties = nested.Properties;
        }

        return UniquePropertyType(properties, segments[^1]);
    }

    static TypeRefSyntax? UniquePropertyType(IEnumerable<PropertySyntax> properties, string name)
    {
        var matches = properties.Where(property => property.Name == name).ToArray();
        return matches.Length == 1 ? matches[0].Type : null;
    }

    static TypeSyntax? NestedType(WorkspaceSyntaxIndex index, TypeRefSyntax type)
    {
        var types = index.Entries.Select(entry => entry.Node).OfType<TypeSyntax>().Where(candidate => candidate.Name == type.Name).ToArray();
        return type.IsCollection || type.IsOptional || types.Length != 1 ? null : types[0];
    }

    static bool KnownType(WorkspaceSyntaxIndex index, string name) => PrimitiveNames.Reserved.Contains(name) ||
        (name == PrimitiveNames.Time && !PrimitiveNames.Claims(index.Entries.Select(entry => entry.Node))) ||
        index.Entries.Count(entry => (entry.Node is ConceptSyntax concept && concept.Name == name) || (entry.Node is TypeSyntax type && type.Name == name)) == 1;
}
