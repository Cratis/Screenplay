// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>A status computed from a query result row, never stored in the read model.</summary>
/// <param name="Field">The name of the status words field.</param>
/// <param name="Cases">The cases in first-match order.</param>
/// <param name="Otherwise">The optional outcome when no case matches.</param>
public sealed record SemanticQueryTone(string Field, ImmutableArray<SemanticQueryToneCase> Cases, SemanticQueryToneOutcome? Otherwise)
{
    /// <summary>Gets the name of the tone value returned with the status words.</summary>
    public string ToneField => Field + "Tone";

    /// <summary>Derives the result property identity without adding a field to the read model.</summary>
    /// <param name="query">The query identity.</param>
    /// <param name="field">The words field or its companion tone field.</param>
    /// <returns>The query result property identity.</returns>
    public static SemanticId ResultFieldId(SemanticId query, string field) => SemanticId.Create(SemanticKind.Property, $"query-tone:{query}:{field}");

    internal bool UsesClock => Cases.Any(@case => UsesClockIn(@case.Condition));

    static bool UsesClockIn(SemanticCondition condition) => condition switch
    {
        SemanticLogicalCondition logical => UsesClockIn(logical.Left) || UsesClockIn(logical.Right),
        SemanticComparison comparison => comparison.Right.Clock is not null,
        _ => false
    };

    internal SemanticProperty WordsProperty(SemanticId query) => ResultProperty(query, Field);

    internal SemanticProperty ToneProperty(SemanticId query) => ResultProperty(query, ToneField);

    SemanticProperty ResultProperty(SemanticId query, string name) => new(
        ResultFieldId(query, name),
        name,
        SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text, isOptional: Otherwise is null),
        false);
}

/// <summary>A conditional query tone outcome.</summary>
/// <param name="Outcome">The displayed words and tone when the condition holds.</param>
/// <param name="Condition">The condition over the read-model row.</param>
public sealed record SemanticQueryToneCase(SemanticQueryToneOutcome Outcome, SemanticCondition Condition);

/// <summary>The result of a matched query tone case.</summary>
/// <param name="Tone">The wire value: success, warning or danger.</param>
/// <param name="Label">The status text or authored localization reference.</param>
public sealed record SemanticQueryToneOutcome(string Tone, string Label);
