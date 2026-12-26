// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Screenplay.Semantics.Execution;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Evaluates portable conditions using the reference evaluator's comparison semantics.
/// </summary>
public static class SemanticConditionEvaluator
{
    /// <summary>
    /// Evaluates a contract-validated condition against command values and optional protected reads.
    /// </summary>
    /// <param name="condition">The comparison or logical condition to evaluate.</param>
    /// <param name="values">The command values keyed by property identity.</param>
    /// <param name="dateTypes">The date comparison participants, as returned by <see cref="SemanticDateComparisons.Participants"/>; dispatch uses the left operand's property.</param>
    /// <param name="reads">The protected read values keyed by read name, then by view property identity.</param>
    /// <returns>Whether the condition holds. Without date dispatch, equality is semantic and ordering requires numbers.</returns>
    /// <exception cref="InvalidSemanticContract">A node, operator or comparison operand is incompatible with the condition.</exception>
    public static bool Evaluate(
        SemanticCondition condition,
        IReadOnlyDictionary<SemanticId, SemanticValue> values,
        IReadOnlyDictionary<SemanticId, SemanticPrimitiveType>? dateTypes = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<SemanticId, SemanticValue>>? reads = null) => Evaluate(condition, new SemanticConditionInputs(values, dateTypes, reads));

    internal static bool Evaluate(SemanticCondition condition, SemanticConditionInputs inputs) => condition switch
    {
        SemanticLogicalCondition { Operator: SemanticLogicalOperator.And } logical => Evaluate(logical.Left, inputs) && Evaluate(logical.Right, inputs),
        SemanticLogicalCondition { Operator: SemanticLogicalOperator.Or } logical => Evaluate(logical.Left, inputs) || Evaluate(logical.Right, inputs),
        SemanticComparison comparison when SemanticPresence.IsTest(comparison) => IsAbsent(comparison.Left.Property, inputs) == (comparison.Operator == SemanticComparisonOperator.Equal),
        SemanticComparison comparison when SemanticClockComparison.Uses(comparison) => SemanticClockComparison.Compare(comparison, inputs),
        SemanticComparison comparison => Compare(comparison, inputs),
        _ => throw new InvalidSemanticContract("Unknown condition node or operator.")
    };

    internal static bool CompareDate(SemanticComparisonOperator op, int result) => op switch
    {
        SemanticComparisonOperator.Equal => result == 0,
        SemanticComparisonOperator.NotEqual => result != 0,
        SemanticComparisonOperator.GreaterThan => result > 0,
        SemanticComparisonOperator.GreaterThanOrEqual => result >= 0,
        SemanticComparisonOperator.LessThan => result < 0,
        SemanticComparisonOperator.LessThanOrEqual => result <= 0,
        _ => throw new InvalidSemanticContract("Unknown date comparison operator.")
    };

    // An omitted value and an explicit null are both absent, so presence is decided before any comparison by type.
    static bool IsAbsent(SemanticId property, SemanticConditionInputs inputs) =>
        (inputs.ResolveProperty?.Invoke(property) ?? inputs.Values.GetValueOrDefault(property)) is null or SemanticNullValue;

    static bool Compare(SemanticComparison comparison, SemanticConditionInputs inputs)
    {
        var arithmetic = !comparison.Left.Arithmetic.IsDefault;
        var left = arithmetic ? SemanticValue.Number(EvaluateArithmetic(comparison.Left.Arithmetic, inputs)) : Operand(comparison.Left, inputs);
        var right = arithmetic ? SemanticValue.Number(NumericOperand(comparison.Right, inputs)) : Operand(comparison.Right, inputs);
        if (comparison.Left.Member is { } member)
        {
            return right is not SemanticNullValue && left is SemanticArrayValue collection && collection.Values.OfType<SemanticCompositeValue>()
                .Any(element => element.Properties.Any(property => property.TargetProperty == member && SemanticValueRules.AreEqual(property.Value, right)));
        }
        if (inputs.DateTypes is not null && inputs.DateTypes.TryGetValue(comparison.Left.Property, out var primitive))
            return CompareDate(comparison.Operator, SemanticDateComparisons.Compare(left, right, primitive));
        if (comparison.Operator is SemanticComparisonOperator.Contains or SemanticComparisonOperator.StartsWith) return TextOrMembership(comparison.Operator, left, right, inputs.FoldCase);
        if (comparison.Operator == SemanticComparisonOperator.Equal) return SemanticValueRules.AreEqual(left, right);
        if (comparison.Operator == SemanticComparisonOperator.NotEqual) return !SemanticValueRules.AreEqual(left, right);
        if (left is not SemanticNumberValue leftNumber || right is not SemanticNumberValue rightNumber)
            throw new InvalidSemanticContract("Ordering condition requires numeric operands.");
        return comparison.Operator switch
        {
            SemanticComparisonOperator.GreaterThan => leftNumber.Value > rightNumber.Value,
            SemanticComparisonOperator.GreaterThanOrEqual => leftNumber.Value >= rightNumber.Value,
            SemanticComparisonOperator.LessThan => leftNumber.Value < rightNumber.Value,
            SemanticComparisonOperator.LessThanOrEqual => leftNumber.Value <= rightNumber.Value,
            _ => throw new InvalidSemanticContract("Unknown comparison operator.")
        };
    }

    static decimal EvaluateArithmetic(ImmutableArray<SemanticArithmeticTerm> terms, SemanticConditionInputs inputs)
    {
        var result = 0m;
        try
        {
            foreach (var term in terms)
            {
                var value = NumericOperand(term.Operand, inputs);
                result = term.Sign == 1 ? result + value : result - value;
            }
        }
        catch (OverflowException)
        {
            throw new InvalidConditionArithmetic("Condition arithmetic exceeds the Decimal range.");
        }
        return result;
    }

    static decimal NumericOperand(SemanticConditionOperand operand, SemanticConditionInputs inputs)
    {
        var value = operand switch
        {
            { Read: { } read } => inputs.Reads?.GetValueOrDefault(read)?.GetValueOrDefault(operand.Property),
            { Property.IsSet: true } => inputs.Values.GetValueOrDefault(operand.Property),
            _ => operand.Value
        };
        return value is SemanticNumberValue number ? number.Value : throw new InvalidConditionArithmetic("A condition arithmetic operand is missing or not numeric.");
    }

    // Only matching query filters fold case; policy conditions compare text ordinally as written.
    // An absent (null) subject never matches, so a missing fact cannot grant access.
    static bool TextOrMembership(SemanticComparisonOperator op, SemanticValue left, SemanticValue right, bool foldCase) => (op, left, right) switch
    {
        (SemanticComparisonOperator.Contains, SemanticTextValue text, SemanticTextValue part) => Fold(text.Value, foldCase).Contains(Fold(part.Value, foldCase), StringComparison.Ordinal),
        (SemanticComparisonOperator.StartsWith, SemanticTextValue text, SemanticTextValue prefix) => Fold(text.Value, foldCase).StartsWith(Fold(prefix.Value, foldCase), StringComparison.Ordinal),
        (SemanticComparisonOperator.Contains, SemanticArrayValue array, _) => array.Values.Any(element => SemanticValueRules.AreEqual(element, right)),
        (_, SemanticNullValue, _) => false,
        _ => throw new InvalidSemanticContract("Text and membership conditions require text or collection operands.")
    };

    static string Fold(string value, bool foldCase) => foldCase ? value.ToLowerInvariant() : value;

    static SemanticValue Operand(SemanticConditionOperand operand, SemanticConditionInputs inputs) =>
        operand switch
        {
            { CallerId: true } => throw new InvalidSemanticContract("A caller identifier operand is resolved before evaluation."),
            { CallerUserName: true } => throw new InvalidSemanticContract("A caller user name operand is resolved before evaluation."),
            { Read: { } read } => inputs.Reads![read].GetValueOrDefault(operand.Property, SemanticValue.Null),
            { Property.IsSet: true } => inputs.ResolveProperty?.Invoke(operand.Property) ?? inputs.Values[operand.Property],
            _ => operand.Value!
        };
}
