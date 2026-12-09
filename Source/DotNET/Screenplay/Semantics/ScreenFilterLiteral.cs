// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Screenplay.Semantics.Serialization;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Semantics;

internal static class ScreenFilterLiteral
{
    internal static decimal? Number(object value)
    {
        try
        {
            return value switch
            {
                double legacy => SemanticModelBinder.BindNumber(legacy),
                ExactNumber exact => exact.Value,
                _ => null
            };
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    internal static SemanticValue? Bind(ExpressionSyntax expression) => expression switch
    {
        LiteralExpressionSyntax { Value: string text } => SemanticValue.Text(text),
        LiteralExpressionSyntax { Value: bool boolean } => SemanticValue.Boolean(boolean),
        LiteralExpressionSyntax { Value: { } value } when Number(value) is { } number => SemanticValue.Number(number),
        _ => null
    };

    internal static SemanticValue Bind(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => SemanticValue.Text(value.GetString()!),
        JsonValueKind.True or JsonValueKind.False => SemanticValue.Boolean(value.GetBoolean()),
        JsonValueKind.Number => SemanticValue.Number(value.GetDecimal()),
        _ => throw new InvalidSemanticContract("A screen data filter must be a non-null scalar literal.")
    };

    internal static JsonElement ToJson(SemanticValue value) => value switch
    {
        SemanticTextValue text => JsonSerializer.SerializeToElement(text.Value),
        SemanticBooleanValue boolean => JsonSerializer.SerializeToElement(boolean.Value),
        SemanticNumberValue number => NumberJson(number.Value),
        _ => throw new InvalidSemanticContract("A screen data filter must be a non-null scalar literal.")
    };

    static JsonElement NumberJson(decimal number)
    {
        using var document = JsonDocument.Parse(CanonicalJson.DecimalText(number));
        return document.RootElement.Clone();
    }
}
