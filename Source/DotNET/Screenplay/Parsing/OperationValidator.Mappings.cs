// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal sealed partial class OperationValidator
{
    static IEnumerable<string> ProperPrefixes(string path)
    {
        var segments = path.Split('.');
        for (var depth = 1; depth < segments.Length; depth++)
        {
            yield return string.Join('.', segments.Take(depth));
        }
    }

    void ValidateMappings(IEnumerable<PropertyMappingSyntax> source, OperationInputs inputs)
    {
        var mappings = source.ToArray();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var allNames = mappings.Select(mapping => mapping.Property).ToHashSet(StringComparer.Ordinal);
        var suppliedPaths = mappings.SelectMany(mapping => ProperPrefixes(mapping.Property).Append(mapping.Property)).ToHashSet(StringComparer.Ordinal);
        foreach (var mapping in mappings)
        {
            if (!names.Add(mapping.Property))
            {
                _context.Error(DiagnosticCodes.InvalidOperationMapping, $"Duplicate operation input mapping '{mapping.Property}'.", mapping.Location);
            }

            if (MappingTarget(mapping, inputs.Operation) is { } target)
            {
                ValidateOverlaps(mapping, allNames);
                ValidateMappingSource(mapping, target, inputs);
            }
        }

        if (inputs.Command is not null)
        {
            ValidateRequiredInputs(inputs.Operation, new(names, suppliedPaths));
        }
    }

    TypeRefSyntax? MappingTarget(PropertyMappingSyntax mapping, OperationSyntax operation)
    {
        var target = PathType(operation.Inputs, mapping.Property, out var missing, inheritOptionality: false);
        if (missing)
        {
            _context.Error(DiagnosticCodes.InvalidOperationMapping, $"Operation '{operation.Name}' declares no input '{mapping.Property}'.", mapping.Location);
        }

        return target;
    }

    void ValidateOverlaps(PropertyMappingSyntax mapping, HashSet<string> allNames)
    {
        foreach (var prefix in ProperPrefixes(mapping.Property).Where(allNames.Contains))
        {
            _context.Error(DiagnosticCodes.InvalidOperationMapping, $"Operation input mapping '{mapping.Property}' overlaps a whole input mapping.", mapping.Location);
        }
    }

    void ValidateMappingSource(PropertyMappingSyntax mapping, TypeRefSyntax target, OperationInputs inputs)
    {
        if (inputs.Command is not null && mapping.Source is PathExpressionSyntax path)
        {
            ValidateCommandSource(mapping, path, target, inputs);
        }
        else if (HasIncompatibleValue(mapping.Source, target, requireComplete: inputs.Command is not null))
        {
            _context.Error(DiagnosticCodes.InvalidOperationMapping, $"Value is incompatible with input '{mapping.Property}' of operation '{inputs.Operation.Name}'.", mapping.Source.Location);
        }
    }

    bool HasIncompatibleValue(ExpressionSyntax expression, TypeRefSyntax target, bool requireComplete) =>
        expression is LiteralExpressionSyntax or ObjectExpressionSyntax or ListExpressionSyntax &&
        (!_values.Compatible(expression, target) || (requireComplete && !CompleteValue(expression, target)));

    void ValidateCommandSource(PropertyMappingSyntax mapping, PathExpressionSyntax path, TypeRefSyntax target, OperationInputs inputs)
    {
        var supplied = CommandSourceType(inputs, path.Path, out var missing);
        if (missing)
        {
            _context.Error(DiagnosticCodes.InvalidOperationMapping, $"Command '{inputs.Command!.Name}' declares no source '{path.Path}'.", mapping.Source.Location);
        }

        if (supplied is not null && _declarations.Compatible(supplied, target) == false)
        {
            _context.Error(DiagnosticCodes.InvalidOperationMapping, $"Source '{path.Path}' is incompatible with input '{mapping.Property}' of operation '{inputs.Operation.Name}'.", mapping.Source.Location);
        }
    }

    TypeRefSyntax? CommandSourceType(OperationInputs inputs, string path, out bool missing)
    {
        var command = inputs.Command!;
        var supplied = PathType(command.Properties, path, out missing);
        var segments = path.Split('.');
        var reads = CommandReadReferences.OperationSources(command.Reads ?? [], segments[0]);
        if (!missing || reads.Length == 0)
        {
            return supplied;
        }

        missing = false;
        var properties = UniqueReadProperties(reads, segments, inputs.Scope);
        return properties is not null ? PathType(properties, string.Join('.', segments.Skip(1)), out missing) : supplied;
    }

    IEnumerable<PropertySyntax>? UniqueReadProperties(ReadsSyntax[] reads, string[] segments, DeclarationScope scope) =>
        reads.Length == 1 && segments.Length > 1 ? _declarations.ViewProperties(reads[0].ReadModel, scope) : null;

    sealed record OperationInputs(OperationSyntax Operation, DeclarationScope Scope, CommandSyntax? Command);
}
