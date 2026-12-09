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

        return FormatTemplateValue(Evaluate(part, fact, readsOccurrence: false), part, fact);
    }

    string FormatTemplateValue(SemanticValue? value, SemanticProjectionValue part, SemanticFact fact) => value switch
    {
        SemanticTextValue text => text.Value,
        SemanticBooleanValue boolean => boolean.Value ? "true" : "false",
        SemanticNumberValue number => number.Value.ToString(CultureInfo.InvariantCulture),
        SemanticNullValue when part is SemanticProjectionEventProperty property => MissingTemplateText(property, fact),
        _ => string.Empty
    };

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
