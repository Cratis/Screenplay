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
        if (Dates(plan, target, candidate).Contains(Reading.Empty)) throw Failure(plan, constraint, candidate);

        var core = ReadCore(plan, constraint, target, candidate);
        var scope = ReadScope(plan, constraint, target, candidate);
        var violated = false;
        foreach (var (fact, claimed) in ActiveClaims(constraint, candidate, history))
        {
            if (ClaimsNothing(plan, claimed, fact)) continue;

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

    // A recorded fact with an empty start or end, or an empty personal length, holds no period.
    // A missing or unreadable value is an error, so the fact is then read as any other claim and refuses.
    static bool ClaimsNothing(SemanticExecutionPlan plan, SemanticConstraintTarget target, SemanticFact fact)
    {
        ImmutableArray<Reading> readings =
        [
            .. Dates(plan, target, fact),
            .. target.Interval!.Length?.Property is { } length ? [Length(plan, fact, length)] : ImmutableArray<Reading>.Empty,
            .. target.Properties.Select(property => Scope(plan, fact, property))
        ];
        return readings.Contains(Reading.Empty) && !readings.Contains(Reading.Unreadable);
    }

    // Empty is null, an empty text or the first instant of the calendar, which is the default of both date types.
    static ImmutableArray<Reading> Dates(SemanticExecutionPlan plan, SemanticConstraintTarget target, SemanticFact fact)
    {
        var interval = target.Interval!;
        var date = IsDate(plan, interval, fact);
        return interval.End is { } end ? [Read(interval.Start), Read(end)] : [Read(interval.Start)];

        Reading Read(SemanticId property) => Value(fact, property) switch
        {
            SemanticNullValue or SemanticTextValue { Value.Length: 0 } => Reading.Empty,
            var value when TryTimestamp(value, date, out var ticks) => ticks == 0 ? Reading.Empty : Reading.Readable,
            _ => Reading.Unreadable
        };
    }

    static Reading Length(SemanticExecutionPlan plan, SemanticFact fact, SemanticId property) => Value(fact, property) switch
    {
        SemanticNullValue or SemanticNumberValue { Value: 0 } when IsPersonal(plan, fact, property) => Reading.Empty,
        SemanticNumberValue { Value: > 0 } number when decimal.Truncate(number.Value) == number.Value => Reading.Readable,
        _ => Reading.Unreadable
    };

    static Reading Scope(SemanticExecutionPlan plan, SemanticFact fact, SemanticId property) =>
        ValidScopeValue(Value(fact, property), SemanticDateComparisons.Primitive(plan.Model.Application, TypeOf(plan, fact, property)))
            ? Reading.Readable
            : Reading.Unreadable;

    static bool IsPersonal(SemanticExecutionPlan plan, SemanticFact fact, SemanticId property)
    {
        var type = TypeOf(plan, fact, property);
        return type.Kind == SemanticTypeReferenceKind.Concept &&
            plan.Model.Application.Concepts.FirstOrDefault(concept => concept.Id == type.Target)?.Compliance?.Personal is not null;
    }

    static bool IsDate(SemanticExecutionPlan plan, SemanticConstraintInterval interval, SemanticFact fact) =>
        SemanticDateComparisons.Primitive(plan.Model.Application, TypeOf(plan, fact, interval.Start)) == SemanticPrimitiveType.Date;

    static SemanticTypeReference TypeOf(SemanticExecutionPlan plan, SemanticFact fact, SemanticId property) =>
        plan.Events[fact.EventContract].Properties.First(candidate => candidate.Id == property).Type;

    static ImmutableArray<SemanticValue> ReadScope(SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticConstraintTarget target, SemanticFact fact) =>
        [.. target.Properties.Select(id => ScopeValue(plan, constraint, fact, id))];

    static SemanticValue ScopeValue(SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticFact fact, SemanticId id)
    {
        var primitive = SemanticDateComparisons.Primitive(plan.Model.Application, TypeOf(plan, fact, id));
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
        var date = IsDate(plan, interval, fact);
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

    static long Timestamp(SemanticValue? value, bool date) =>
        TryTimestamp(value, date, out var ticks) ? ticks : throw new OverflowException();

    static bool TryTimestamp(SemanticValue? value, bool date, out long ticks)
    {
        ticks = 0;
        if (value is not SemanticTextValue text) return false;
        if (date)
        {
            if (!DateOnly.TryParseExact(text.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var calendar)) return false;
            ticks = calendar.DayNumber * TimeSpan.TicksPerDay;
            return true;
        }

        if (!SemanticDateComparisons.TryParseInstant(text.Value, out var instant)) return false;
        ticks = instant.UtcTicks;
        return true;
    }

    static SemanticValue? Value(SemanticFact fact, SemanticId property) =>
        fact.Values.FirstOrDefault(entry => entry.TargetProperty == property)?.Value;

    static InvalidIntervalFact Failure(SemanticExecutionPlan plan, SemanticConstraint constraint, SemanticFact fact) =>
        new($"Constraint '{constraint.Name}' cannot read a valid interval from '{plan.Events[fact.EventContract].Name}'.");

    enum Reading
    {
        Readable,
        Empty,
        Unreadable
    }

    [StructLayout(LayoutKind.Auto)]
    readonly record struct Core(long Start, long End, long BufferedStart, long BufferedEnd);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1064", Justification = "Internal control flow translated to a public Contract rejection by the evaluator.")]
sealed class InvalidIntervalFact(string message) : Exception(message);
