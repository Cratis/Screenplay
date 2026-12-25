// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Cratis.Screenplay.Semantics.Execution;

internal sealed class SemanticQueryComputedFieldEvaluation(SemanticKeyedQuery query, SemanticReadModel readModel, SemanticClockContext? clock)
{
    internal ImmutableArray<SemanticReadModelInstance> Decorate(ImmutableArray<SemanticReadModelInstance> rows) =>
        query.ComputedFields.IsEmpty ? rows : [.. rows.Select(DecorateRow)];

    SemanticReadModelInstance DecorateRow(SemanticReadModelInstance row) => row with
    {
        Values = row.Values.AddRange(query.ComputedFields.Select(field =>
            new SemanticPropertyValue(field.ResultProperty(query.Id, readModel).Id, Days(field, row))))
    };

    SemanticValue Days(SemanticQueryComputedField field, SemanticReadModelInstance row)
    {
        // Both dates are read before the null check, so a malformed date is refused even when the other one is missing.
        var from = Date(field.From, row);
        var to = Date(field.To, row);
        return from is { } first && to is { } last ? SemanticValue.Number(last.DayNumber - first.DayNumber) : SemanticValue.Null;
    }

    DateOnly? Date(SemanticQueryDateOperand operand, SemanticReadModelInstance row)
    {
        if (operand.Property is not { } property)
            return clock?.LocalToday ?? throw new InvalidSemanticContract("A computed query field that reads 'today' needs the execution instant.");

        var value = row.Values.FirstOrDefault(candidate => candidate.TargetProperty == property)?.Value;
        if (value is null or SemanticNullValue) return null;
        return value is SemanticTextValue text && DateOnly.TryParseExact(text.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new InvalidSemanticContract("A computed query field requires valid calendar dates.");
    }
}
