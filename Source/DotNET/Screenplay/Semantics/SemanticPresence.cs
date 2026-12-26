// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

// A presence test compares a direct command property with null in the condition of a command production (ESM v88).
// The binder, validator, version selection and evaluator all share these rules, so what a condition proves never disagrees between them.
internal static class SemanticPresence
{
    static readonly SemanticConditionOperand _null = new(default, SemanticValue.Null);

    internal static bool IsTest(SemanticComparison comparison) =>
        comparison.Operator is SemanticComparisonOperator.Equal or SemanticComparisonOperator.NotEqual &&
        comparison.Left is { Property.IsSet: true } left &&
        left == new SemanticConditionOperand(left.Property, null) &&
        comparison.Right == _null;

    internal static bool ComparesNull(SemanticComparison comparison) =>
        comparison.Left?.Value is SemanticNullValue || comparison.Right?.Value is SemanticNullValue;

    internal static bool ComparesNull(SemanticCondition? condition) => condition switch
    {
        SemanticComparison comparison => ComparesNull(comparison),
        SemanticLogicalCondition logical => ComparesNull(logical.Left) || ComparesNull(logical.Right),
        _ => false
    };

    // An 'or' proves nothing, even when both sides test the same property.
    internal static ImmutableHashSet<SemanticId> Proven(SemanticCondition? condition) => condition switch
    {
        SemanticComparison { Operator: SemanticComparisonOperator.NotEqual } comparison when IsTest(comparison) => [comparison.Left.Property],
        SemanticLogicalCondition { Operator: SemanticLogicalOperator.And } logical => Proven(logical.Left).Union(Proven(logical.Right)),
        _ => []
    };

    internal static Dictionary<TKey, SemanticProperty> Narrow<TKey>(Dictionary<TKey, SemanticProperty> properties, SemanticCondition? condition)
        where TKey : notnull
    {
        var proven = Proven(condition);
        return proven.IsEmpty
            ? properties
            : properties.ToDictionary(
                entry => entry.Key,
                entry => proven.Contains(entry.Value.Id) ? entry.Value with { Type = entry.Value.Type with { IsOptional = false } } : entry.Value,
                properties.Comparer);
    }
}
