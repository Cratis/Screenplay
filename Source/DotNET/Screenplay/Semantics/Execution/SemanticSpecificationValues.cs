// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>Formats values for specification reports, using the declared types to withhold protected values.</summary>
internal sealed class SemanticSpecificationValues(SemanticApplication application)
{
    internal bool HasProtectedConcepts => application.Concepts.Any(SemanticPropertyTypeMismatch.IsWithheld);

    // Read-model keys are derived expressions and do not have a declared type here.
    internal string UntypedKey(SemanticValue key) => HasProtectedConcepts ? "<withheld>" : Plain(key, null);

    internal string Value(SemanticValue? value, SemanticTypeReference? type) =>
        type is null || SemanticPropertyTypeMismatch.IsWithheld(application.Concepts.FirstOrDefault(concept => concept.Id == type.Target))
            ? "<withheld>"
            : Plain(value, type);

    internal string Properties(ImmutableArray<SemanticProperty> declarations, ImmutableArray<SemanticPropertyValue> values) =>
        string.Join(", ", values.Select(value =>
        {
            var property = declarations.FirstOrDefault(property => property.Id == value.TargetProperty);
            return $"{property?.Name ?? value.TargetProperty.ToString()} = {Value(value.Value, property?.Type)}";
        }));

    internal string Change(SemanticValue? expected, SemanticValue? actual, SemanticTypeReference? type) =>
        $"expected {Value(expected, type)}, actual {Value(actual, type)}";

    string Plain(SemanticValue? value, SemanticTypeReference? type) => value switch
    {
        null => "<missing>",
        SemanticNullValue => "null",
        SemanticTextValue text => JsonSerializer.Serialize(text.Value),
        SemanticArrayValue array => $"[{string.Join(", ", array.Values.Select(item => Plain(item, type)))}]",
        SemanticCompositeValue composite => $"{{{Properties(application.Types.FirstOrDefault(candidate => candidate.Id == type?.Target)?.Properties ?? [], composite.Properties)}}}",
        _ => SemanticValueRules.Text(value)
    };
}
