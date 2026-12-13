// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal static partial class SpecificationValueConsistencyValidator
{
    /// <summary>
    /// Recognizes a statically stated scalar value, including enum members.
    /// </summary>
    /// <param name="expression">The authored expression.</param>
    /// <param name="type">The field's own type.</param>
    /// <param name="declarations">The application declarations.</param>
    /// <param name="value">The recognized scalar.</param>
    /// <returns>Whether the value is statically known.</returns>
    public static bool TryValue(ExpressionSyntax expression, TypeRefSyntax? type, ConsistencyDeclarations declarations, out object? value)
    {
        var enumeration = type is null ? null : declarations.Enumeration(type);
        if (type is { IsCollection: true } && expression is ListExpressionSyntax list && HasKnownItemType(type, declarations))
        {
            return TryListValue(list, type, declarations, out value);
        }

        if (type is { IsCollection: false } && expression is ObjectExpressionSyntax obj && declarations.TypeProperties(type.Name) is { } properties)
        {
            return TryObjectValue(obj, properties, declarations, out value);
        }

        return TryScalarValue(expression, enumeration, out value);
    }

    static bool HasKnownItemType(TypeRefSyntax collection, ConsistencyDeclarations declarations)
    {
        var itemType = collection with { IsCollection = false };
        return declarations.Compatible(itemType, itemType) == true;
    }

    static bool TryListValue(ListExpressionSyntax list, TypeRefSyntax type, ConsistencyDeclarations declarations, out object? value)
    {
        value = null;
        var items = new List<string>();
        var itemType = type with { IsCollection = false, IsOptional = false };
        foreach (var item in list.Items)
        {
            if (!TryValue(item, itemType, declarations, out var known))
            {
                return false;
            }

            items.Add(Canonical(known));
        }

        value = new StructuredKnownValue($"[{string.Join(',', items)}]");
        return true;
    }

    static bool TryObjectValue(ObjectExpressionSyntax obj, IEnumerable<PropertySyntax> properties, ConsistencyDeclarations declarations, out object? value)
    {
        value = null;
        var members = new List<(string Name, string Value)>();
        foreach (var member in obj.Members)
        {
            var property = declarations.Property(properties, member.Name, out _);
            if (property is null || !TryValue(member.Value, property.Type, declarations, out var known))
            {
                return false;
            }

            members.Add((member.Name, Canonical(known)));
        }

        value = new StructuredKnownValue($"{{{string.Join(',', members.OrderBy(member => member.Name, StringComparer.Ordinal).Select(member => $"{JsonSerializer.Serialize(member.Name)}:{member.Value}"))}}}");
        return true;
    }

    static bool TryScalarValue(ExpressionSyntax expression, ConceptSyntax? enumeration, out object? value)
    {
        value = null;
        if (expression is LiteralExpressionSyntax literal)
        {
            value = enumeration is not null && literal.Value is string text ? Member(text, enumeration.Name) : literal.Value;
            return true;
        }

        if (expression is PathExpressionSyntax path && enumeration is not null)
        {
            value = Member(path.Path, enumeration.Name);
            return true;
        }

        return false;
    }

    static string Canonical(object? value) => value switch
    {
        StructuredKnownValue structured => structured.Canonical,
        ExactNumber exact => exact.CanonicalText,
        _ => JsonSerializer.Serialize(value)
    };

    static string Member(string value, string enumeration) => value.StartsWith($"{enumeration}.", StringComparison.Ordinal)
        ? value[(enumeration.Length + 1)..]
        : value;

    sealed record StructuredKnownValue(string Canonical);
}
