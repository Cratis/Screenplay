// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

/// <summary>A signed whole-day difference computed for a query result row, never stored in the read model.</summary>
/// <param name="Field">The name of the result field.</param>
/// <param name="From">The date the days are counted from.</param>
/// <param name="To">The date the days are counted to.</param>
public sealed record SemanticQueryComputedField(string Field, SemanticQueryDateOperand From, SemanticQueryDateOperand To)
{
    internal bool UsesClock => From.Property is null || To.Property is null;

    /// <summary>Derives the result property identity without adding a field to the read model.</summary>
    /// <param name="query">The query identity.</param>
    /// <param name="field">The computed field name.</param>
    /// <returns>The query result property identity.</returns>
    public static SemanticId ResultFieldId(SemanticId query, string field) => SemanticId.Create(SemanticKind.Property, $"query-computed:{query}:{field}");

    internal SemanticProperty ResultProperty(SemanticId query, SemanticReadModel readModel) => new(
        ResultFieldId(query, Field),
        Field,
        SemanticTypeReference.ForPrimitive(
            SemanticPrimitiveType.WholeNumber,
            isOptional: readModel.Properties.Any(property => property.Type.IsOptional && (property.Id == From.Property || property.Id == To.Property))),
        false);
}

/// <summary>A date a computed query field reads.</summary>
/// <param name="Property">The read-model date property, or <see langword="null"/> for the query's local date, 'today'.</param>
public sealed record SemanticQueryDateOperand(SemanticId? Property);
