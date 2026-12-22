// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

internal sealed class SemanticQueryToneEvaluation(SemanticKeyedQuery query, SemanticQueryTone tone, SemanticExecutionPlan plan, SemanticClockContext? clock)
{
    readonly SemanticId _words = tone.WordsProperty(query.Id).Id;
    readonly SemanticId _severity = tone.ToneProperty(query.Id).Id;
    readonly IReadOnlyDictionary<SemanticId, SemanticPrimitiveType> _dates = DateMembers(plan, query.ReadModel);

    internal static ImmutableArray<SemanticReadModelInstance> KeepMatchingRows(
        SemanticCondition condition,
        SemanticExecutionPlan plan,
        SemanticId model,
        SemanticClockContext? clock,
        ImmutableArray<SemanticReadModelInstance> rows)
    {
        var dates = DateMembers(plan, model);
        return [.. rows.Where(row => Matches(condition, new(row.Values.ToDictionary(value => value.TargetProperty, value => value.Value), dates, Clock: clock)))];
    }

    internal ImmutableArray<SemanticReadModelInstance> Decorate(ImmutableArray<SemanticReadModelInstance> rows) => [.. rows.Select(DecorateRow)];

    static Dictionary<SemanticId, SemanticPrimitiveType> DateMembers(SemanticExecutionPlan plan, SemanticId model) =>
        plan.ReadModels[model].Properties.Select(property => (property.Id, Primitive: SemanticDateComparisons.Primitive(plan.Model.Application, property.Type)))
            .Where(pair => SemanticDateComparison.IsChronological(pair.Primitive)).ToDictionary(pair => pair.Id, pair => pair.Primitive);

    static bool Matches(SemanticCondition condition, SemanticConditionInputs inputs) => condition switch
    {
        SemanticLogicalCondition { Operator: SemanticLogicalOperator.And } logical => Matches(logical.Left, inputs) && Matches(logical.Right, inputs),
        SemanticLogicalCondition logical => Matches(logical.Left, inputs) || Matches(logical.Right, inputs),
        SemanticComparison comparison => Compare(comparison, inputs),
        _ => throw new InvalidSemanticContract("Unknown query tone condition.")
    };

    static bool Compare(SemanticComparison comparison, SemanticConditionInputs inputs)
    {
        var left = inputs.Values.GetValueOrDefault(comparison.Left.Property, SemanticValue.Null);
        if (comparison.Right.Value is SemanticNullValue)
            return left is SemanticNullValue && comparison.Operator == SemanticComparisonOperator.Equal;
        return left is not SemanticNullValue && SemanticConditionEvaluator.Evaluate(comparison, inputs);
    }

    SemanticReadModelInstance DecorateRow(SemanticReadModelInstance row)
    {
        var values = row.Values.ToDictionary(value => value.TargetProperty, value => value.Value);
        var inputs = new SemanticConditionInputs(values, _dates, Clock: clock);
        var outcome = tone.Cases.FirstOrDefault(@case => Matches(@case.Condition, inputs))?.Outcome ?? tone.Otherwise;
        return row with
        {
            Values = row.Values.Add(new(_words, outcome is null ? SemanticValue.Null : SemanticValue.Text(outcome.Label)))
                .Add(new(_severity, outcome is null ? SemanticValue.Null : SemanticValue.Text(outcome.Tone)))
        };
    }
}
