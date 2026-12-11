// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Cratis.Screenplay.Semantics.Execution;

static class SemanticIntervalEnforcement
{
    internal static bool ViolatesNonOverlappingInterval(
        SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticFact candidate, ImmutableArray<SemanticFact> history)
    {
        var target = SemanticConstraintEnforcement.Target(constraint, candidate.EventContract)!;
        var core = ReadCore(plan, constraint, target, candidate);
        var scope = ReadScope(plan, constraint, target, candidate);
        var violated = false;
        foreach (var (fact, claimed) in ActiveClaims(constraint, candidate, history))
        {
            var otherScope = ReadScope(plan, constraint, claimed, fact);
            if (!SemanticConstraintEnforcement.SameValue(scope, otherScope, false)) continue;

            var other = ReadCore(plan, constraint, claimed, fact);
            violated |= (core.BufferedStart < other.End && other.Start < core.BufferedEnd) ||
                (other.BufferedStart < core.End && core.Start < other.BufferedEnd);
        }

        return violated;
    }

    static Dictionary<SemanticValue, (SemanticFact Fact, SemanticConstraintTarget Target)>.ValueCollection ActiveClaims(
        SemanticConstraint constraint, SemanticFact candidate, ImmutableArray<SemanticFact> history)
    {
        // Only the last claim or release matters. Do not interpret superseded facts.
        var claims = new Dictionary<SemanticValue, (SemanticFact Fact, SemanticConstraintTarget Target)>();
        foreach (var fact in history)
        {
            var owner = SemanticConstraintEnforcement.SourceOf(fact, candidate.Destination);
            if (SemanticValueRules.AreEqual(owner, candidate.Destination)) continue;
            if (constraint.ReleasedBy.Contains(fact.EventContract)) claims.Remove(owner);
            else if (SemanticConstraintEnforcement.Target(constraint, fact.EventContract) is { } target) claims[owner] = (fact, target);
        }

        return claims.Values;
    }

    static ImmutableArray<SemanticValue> ReadScope(SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticConstraintTarget target, SemanticFact fact) =>
        [.. target.Properties.Select(id => ScopeValue(plan, constraint, fact, id))];

    static SemanticValue ScopeValue(SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticFact fact, SemanticId id)
    {
        var type = plan.Events[fact.EventContract].Properties.First(property => property.Id == id).Type;
        var primitive = SemanticDateComparisons.Primitive(plan.Model.Application, type);
        var value = Value(fact, id);
        if (!ValidScopeValue(value, primitive)) throw Failure(plan, constraint, fact);
        return constraint.IgnoreCasing && primitive == SemanticPrimitiveType.Text && value is SemanticTextValue normalized
            ? new SemanticTextValue(normalized.Value.ToLowerInvariant())
            : value!;
    }

    static bool ValidScopeValue(SemanticValue? value, SemanticPrimitiveType primitive) => value switch
    {
        SemanticTextValue text when primitive == SemanticPrimitiveType.DateTime => SemanticDateComparisons.TryParseInstant(text.Value, out _),
        SemanticTextValue text => SemanticValueRules.ValidateText(text.Value, primitive),
        SemanticNumberValue number when primitive == SemanticPrimitiveType.WholeNumber => decimal.Truncate(number.Value) == number.Value,
        SemanticNumberValue => primitive == SemanticPrimitiveType.DecimalNumber,
        SemanticBooleanValue => primitive == SemanticPrimitiveType.Boolean,
        _ => false
    };

    static Core ReadCore(SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticConstraintTarget target, SemanticFact fact)
    {
        var interval = target.Interval!;
        var @event = plan.Events[fact.EventContract];
        var type = @event.Properties.First(property => property.Id == interval.Start).Type;
        var date = SemanticDateComparisons.Primitive(plan.Model.Application, type) == SemanticPrimitiveType.Date;
        try
        {
            var start = Timestamp(Value(fact, interval.Start), date);
            var end = interval.End is { } property
                ? Timestamp(Value(fact, property), date)
                : checked(start + Offset(interval.Length!, fact));
            var bufferedStart = checked(start - Buffer(constraint.Buffer?.Before));
            var bufferedEnd = checked(end + Buffer(constraint.Buffer?.After));
            if (start < end && bufferedStart >= 0 && bufferedEnd <= DateTime.MaxValue.Ticks)
                return new(start, end, bufferedStart, bufferedEnd);
        }
        catch (OverflowException)
        {
            throw Failure(plan, constraint, fact);
        }

        throw Failure(plan, constraint, fact);

        long Buffer(SemanticIntervalLength? length) => length is null ? 0 : Offset(length, fact);
    }

    static long Offset(SemanticIntervalLength length, SemanticFact fact)
    {
        var amount = length.Amount ?? LengthFrom(fact, length.Property!.Value);
        var multiplier = length.Unit switch
        {
            SemanticClockUnit.Day => TimeSpan.TicksPerDay,
            SemanticClockUnit.Hour => TimeSpan.TicksPerHour,
            _ => TimeSpan.TicksPerMinute
        };
        return checked((long)amount * multiplier);
    }

    static decimal LengthFrom(SemanticFact fact, SemanticId property) =>
        Value(fact, property) is SemanticNumberValue { Value: > 0 } number && number.Value == decimal.Truncate(number.Value)
            ? number.Value
            : throw new OverflowException();

    static long Timestamp(SemanticValue? value, bool date)
    {
        if (value is SemanticTextValue text)
        {
            if (date && DateOnly.TryParseExact(text.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var calendar))
                return calendar.DayNumber * TimeSpan.TicksPerDay;
            if (!date && SemanticDateComparisons.TryParseInstant(text.Value, out var instant)) return instant.UtcTicks;
        }

        throw new OverflowException();
    }

    static SemanticValue? Value(SemanticFact fact, SemanticId property) =>
        fact.Values.FirstOrDefault(entry => entry.TargetProperty == property)?.Value;

    static InvalidIntervalFact Failure(SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticFact fact) =>
        new($"Constraint '{constraint.Name}' cannot read a valid interval from '{plan.Events[fact.EventContract].Name}'.");

    [StructLayout(LayoutKind.Auto)]
    readonly record struct Core(long Start, long End, long BufferedStart, long BufferedEnd);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1064", Justification = "Internal control flow translated to a public Contract rejection by the evaluator.")]
sealed class InvalidIntervalFact(string message) : Exception(message);
