// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class GraphQueryValidator
{
    private sealed partial class QueryValidation
    {
        static bool TypesDiffer(PropertySyntax source, PropertySyntax target) =>
            source.Type.Name != target.Type.Name || source.Type.IsCollection != target.Type.IsCollection;

        static string ScreenplaySyntaxText(PropertySyntax property) => property.Type.Name + (property.Type.IsCollection ? "[]" : string.Empty);

        static bool IsCollectAlias(GraphCollectSyntax collect, GraphReturnSyntax @return) =>
            @return.Alias == collect.Hop.Alias || @return.Alias == collect.Hop.Node.Alias;

        static bool IsCollectable(TypeRefSyntax target) => target.IsCollection || target.IsOptional;

        static bool IsMissing(PropertySyntax property, HashSet<string> assigned) => !property.Type.IsOptional && !assigned.Contains(property.Name);

        void ValidateReturns(Dictionary<string, ReadModelSyntax> readModels, Dictionary<string, TypeSyntax> types, bool hasCollects)
        {
            if (!readModels.TryGetValue(_query.ReturnType.Name, out var readModel)) return;
            var declared = readModel.Properties.ToDictionary(candidate => candidate.Name, StringComparer.Ordinal);
            var assigned = new HashSet<string>(StringComparer.Ordinal);
            foreach (var @return in _query.Returns)
            {
                var target = FindReturnTarget((@return.Property, @return.Location), readModel.Name, declared, assigned);
                if (target is not null) ValidateScalarReturn(@return, target, readModel.Name);
            }

            ValidateRequiredReturns(readModel, declared, assigned);
            if (hasCollects) ValidateCollects(readModel, types);
        }

        void ValidateRequiredReturns(ReadModelSyntax readModel, Dictionary<string, PropertySyntax> declared, HashSet<string> assigned)
        {
            var collected = _query.Collects.Select(collect => collect.Property).ToHashSet(StringComparer.Ordinal);
            foreach (var missing in declared.Values.Where(candidate => IsMissing(candidate, assigned) && !collected.Contains(candidate.Name)))
            {
                _context.Error(DiagnosticCodes.GraphQueryReturnMismatch, $"Query '{_query.Name}' does not return '{missing.Name}', which read model '{readModel.Name}' requires", _query.Location);
            }
        }

        PropertySyntax? FindReturnTarget((string Name, SourceLocation Location) assignment, string readModel, Dictionary<string, PropertySyntax> declared, HashSet<string> assigned)
        {
            var (name, location) = assignment;
            if (!assigned.Add(name))
            {
                _context.Error(DiagnosticCodes.GraphQueryReturnMismatch, $"'{name}' is returned twice", location);
                return null;
            }

            if (declared.TryGetValue(name, out var target)) return target;
            _context.Error(DiagnosticCodes.GraphQueryReturnMismatch, $"Read model '{readModel}' has no property '{name}'", location);
            return null;
        }

        void ValidateScalarReturn(GraphReturnSyntax @return, PropertySyntax target, string readModel)
        {
            var source = ResolveProperty(@return.Alias, @return.Source, @return.Location);
            if (source is null) return;
            if (RequiresOptionalTarget(@return.Alias, target))
            {
                _context.Error(DiagnosticCodes.GraphQueryOptionalReturn, $"'{@return.Alias}' comes from an 'optional match', so '{@return.Property}' can be absent - make it optional on read model '{readModel}'", @return.Location);
            }

            if (TypesDiffer(source, target))
            {
                _context.Error(DiagnosticCodes.GraphQueryReturnMismatch, $"'{@return.Property}' is a {ScreenplaySyntaxText(target)}, but '{@return.Alias}.{@return.Source}' is a {ScreenplaySyntaxText(source)}", @return.Location);
            }
        }

        bool RequiresOptionalTarget(string alias, PropertySyntax target) => _aliases.TryGetValue(alias, out var origin) && origin.Optional && !target.Type.IsOptional;

        void ValidateCollects(ReadModelSyntax readModel, Dictionary<string, TypeSyntax> types)
        {
            var declared = readModel.Properties.ToDictionary(candidate => candidate.Name, StringComparer.Ordinal);
            var assigned = _query.Returns.Select(@return => @return.Property).ToHashSet(StringComparer.Ordinal);
            foreach (var collect in _query.Collects)
            {
                var target = FindReturnTarget((collect.Property, collect.Location), readModel.Name, declared, assigned);
                if (target is not null) ValidateCollectType(collect, target, readModel.Name, types);
            }
        }

        void ValidateCollectType(GraphCollectSyntax collect, PropertySyntax target, string readModel, Dictionary<string, TypeSyntax> types)
        {
            if (!types.TryGetValue(target.Type.Name, out var row) || !IsCollectable(target.Type))
            {
                _context.Error(DiagnosticCodes.GraphCollectTargetMismatch, $"'{collect.Property}' of read model '{readModel}' must be a list of a composite type ('{target.Type.Name}[]') or an optional composite type ('{target.Type.Name} optional') to be collected", collect.Location);
                return;
            }

            ValidateCollectRow(collect, row);
        }

        void ValidateCollectRow(GraphCollectSyntax collect, TypeSyntax row)
        {
            var properties = row.Properties.ToDictionary(candidate => candidate.Name, StringComparer.Ordinal);
            var assigned = new HashSet<string>(StringComparer.Ordinal);
            foreach (var @return in collect.Returns)
            {
                if (!IsCollectAlias(collect, @return))
                {
                    _context.Error(DiagnosticCodes.InvalidGraphCollect, $"'{@return.Property}' of collect '{collect.Property}' reads '{@return.Alias}' - a collected row reads the collected node or edge only", @return.Location);
                    continue;
                }

                if (!assigned.Add(@return.Property))
                {
                    _context.Error(DiagnosticCodes.GraphCollectTargetMismatch, $"'{@return.Property}' of collect '{collect.Property}' is assigned twice", @return.Location);
                    continue;
                }

                ValidateCollectReturn(@return, row.Name, properties);
            }

            foreach (var missing in row.Properties.Where(candidate => IsMissing(candidate, assigned)))
            {
                _context.Error(DiagnosticCodes.GraphCollectTargetMismatch, $"Collect '{collect.Property}' does not assign '{missing.Name}', which type '{row.Name}' requires", collect.Location);
            }
        }

        void ValidateCollectReturn(GraphReturnSyntax @return, string type, Dictionary<string, PropertySyntax> properties)
        {
            if (!properties.TryGetValue(@return.Property, out var target))
            {
                _context.Error(DiagnosticCodes.GraphCollectTargetMismatch, $"Type '{type}' has no property '{@return.Property}'", @return.Location);
                return;
            }

            var source = ResolveProperty(@return.Alias, @return.Source, @return.Location);
            if (source is not null && TypesDiffer(source, target))
            {
                _context.Error(DiagnosticCodes.GraphCollectTargetMismatch, $"'{@return.Property}' of type '{type}' is a {ScreenplaySyntaxText(target)}, but '{@return.Alias}.{@return.Source}' is a {ScreenplaySyntaxText(source)}", @return.Location);
            }
        }
    }
}
