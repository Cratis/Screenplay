// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Screenplay.Semantics.Execution;

internal sealed partial class SemanticScopedProjection
{
    string FormatTemplatePart(SemanticProjectionValue part, SemanticFact fact)
    {
        if (part is SemanticProjectionEventContextValue { Path: var path } && IsCausedByPath(path) && fact.CausedBy is null)
        {
            return string.Empty;
        }

        return FormatTemplateValue(Evaluate(part, fact, readsOccurrence: true), part, fact);
    }

    string FormatTemplateValue(SemanticValue? value, SemanticProjectionValue part, SemanticFact fact) => value switch
    {
        SemanticTextValue text => FormatTemplateText(text.Value, part, fact),
        SemanticBooleanValue boolean => boolean.Value ? "true" : "false",
        SemanticNumberValue number => number.Value.ToString(CultureInfo.InvariantCulture),
        SemanticNullValue when part is SemanticProjectionEventProperty property => MissingTemplateText(property, fact),
        _ => string.Empty
    };

    string FormatTemplateText(string text, SemanticProjectionValue part, SemanticFact fact)
    {
        if (part is SemanticProjectionEventContextValue context &&
            string.Equals(context.Path, "occurred", StringComparison.Ordinal) && fact.Occurred is { } occurred)
        {
            return occurred.ToString("O", CultureInfo.InvariantCulture);
        }

        return part is SemanticProjectionEventProperty property && Primitive(TemplatePropertyType(property, fact)) == SemanticPrimitiveType.DateTime &&
            DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp)
            ? timestamp.ToString("O", CultureInfo.InvariantCulture)
            : text;
    }

    string MissingTemplateText(SemanticProjectionEventProperty property, SemanticFact fact)
    {
        var type = TemplatePropertyType(property, fact);
        return !type.IsOptional && Primitive(type) is SemanticPrimitiveType.WholeNumber or SemanticPrimitiveType.DecimalNumber
            ? "0"
            : string.Empty;
    }

    SemanticTypeReference TemplatePropertyType(SemanticProjectionEventProperty property, SemanticFact fact)
    {
        var contract = plan.Events[fact.EventContract];
        var type = contract.Properties.Single(candidate => candidate.Id == property.Path[0]).Type;
        var optional = type.IsOptional;
        foreach (var segment in property.Path[1..])
        {
            type = _types[type.Target].Properties.Single(candidate => candidate.Id == segment).Type;
            optional |= type.IsOptional;
        }

        return optional ? type with { IsOptional = true } : type;
    }
}
