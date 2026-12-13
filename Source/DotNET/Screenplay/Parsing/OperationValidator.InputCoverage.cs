// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal sealed partial class OperationValidator
{
    static bool CanOmit(TypeRefSyntax type, string path, SuppliedInputs supplied) => type.IsOptional && !supplied.Paths.Contains(path);

    void ValidateRequiredInputs(OperationSyntax operation, SuppliedInputs supplied)
    {
        foreach (var input in operation.Inputs)
        {
            if (!Covered(input.Type, input.Name, supplied, new(StringComparer.Ordinal)))
            {
                _context.Error(DiagnosticCodes.InvalidOperationMapping, $"Production of operation '{operation.Name}' supplies no value for required input '{input.Name}'.", operation.Location);
            }
        }
    }

    bool CompleteValue(ExpressionSyntax value, TypeRefSyntax type)
    {
        if (value is ListExpressionSyntax list && type.IsCollection)
        {
            return list.Items.All(item => CompleteValue(item, type with { IsCollection = false, IsOptional = false }));
        }

        if (value is not ObjectExpressionSyntax obj || _declarations.TypeProperties(type.Name) is not { } properties)
        {
            return true;
        }

        var members = obj.Members.ToLookup(member => member.Name, StringComparer.Ordinal);
        return properties.All(property =>
            (property.Type.IsOptional || members[property.Name].Any()) &&
            members[property.Name].All(member => CompleteValue(member.Value, property.Type)));
    }

    bool Covered(TypeRefSyntax type, string path, SuppliedInputs supplied, HashSet<string> seen)
    {
        if (supplied.Whole.Contains(path) || CanOmit(type, path, supplied))
        {
            return true;
        }

        if (type.IsCollection || !seen.Add(type.Name))
        {
            return false;
        }

        if (_declarations.TypeProperties(type.Name) is not { } properties)
        {
            return supplied.Paths.Contains(path) && _declarations.Compatible(type, type) is null;
        }

        return properties.All(property => Covered(property.Type, $"{path}.{property.Name}", supplied, new(seen, StringComparer.Ordinal)));
    }

    TypeRefSyntax? PathType(IEnumerable<PropertySyntax> properties, string path, out bool missing, bool inheritOptionality = true)
    {
        var property = _declarations.Property(properties, path, out missing);
        if (property is null)
        {
            return null;
        }

        var type = property.Type;
        foreach (var prefix in ProperPrefixes(path))
        {
            var parent = _declarations.Property(properties, prefix, out _);
            if (parent is not null)
            {
                type = type with { IsOptional = type.IsOptional || (inheritOptionality && parent.Type.IsOptional), IsCollection = type.IsCollection || parent.Type.IsCollection };
            }
        }

        return type;
    }

    sealed record SuppliedInputs(HashSet<string> Whole, HashSet<string> Paths);
}
