// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Screenplay.Semantics.Execution;

// One evaluation instant and the calendar zone resolved for it (decisions 0106 and 0107). Evaluating one instant per
// command keeps every clock operand of that command consistent.
internal sealed class SemanticClockContext(DateTimeOffset instant, TimeZoneInfo zone)
{
    internal DateTimeOffset Instant { get; } = instant;

    internal TimeZoneInfo Zone { get; } = zone;

    internal DateOnly LocalToday => LocalDate(Instant);

    internal SemanticPrimitiveType Primitive(SemanticClockOperand operand) =>
        operand.Kind == SemanticClockKind.Today || operand.DateOf ? SemanticPrimitiveType.Date : SemanticPrimitiveType.DateTime;

    internal SemanticValue Value(SemanticClockOperand operand) => operand.Kind == SemanticClockKind.Today ? Today(operand) : Now(operand);

    internal SemanticValue Value(SemanticClockOperand operand, SemanticConditionInputs inputs)
    {
        if (operand.AmountFrom is not { } reference) return Value(operand);
        var path = reference.Read is { } read ? $"{read}.{reference.Property}" : reference.Property.ToString();
        var values = reference.Read is { } alias ? inputs.Reads?.GetValueOrDefault(alias) : inputs.Values;
        var amount = ReadAmount(values?.GetValueOrDefault(reference.Property), path);
        if (operand.Kind == SemanticClockKind.Today && decimal.Truncate(amount) != amount)
            throw new InvalidClockAmount($"Clock offset '{path}' must be whole for 'today'.");

        try
        {
            return operand.Kind == SemanticClockKind.Today
                ? Date(LocalDate(Instant).AddDays(checked((int)amount * operand.Amount)))
                : FormatInstant(operand, Instant.ToUniversalTime().AddTicks(DurationTicks(operand.Unit, amount, operand.Amount)));
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or OverflowException)
        {
            throw new InvalidClockAmount($"Clock offset '{path}' is out of range.");
        }
    }

    // 'date of x': the local date of the instant x in the resolved zone.
    internal SemanticValue DateOf(SemanticValue instant) =>
        instant is SemanticTextValue text && SemanticDateComparisons.TryParseInstant(text.Value, out var moment)
            ? Date(LocalDate(moment))
            : throw new InvalidSemanticContract("'date of' requires a date-time with an explicit offset.");

    static decimal ReadAmount(SemanticValue? value, string path) => value switch
    {
        null or SemanticNullValue => throw new InvalidClockAmount($"Clock offset '{path}' is null."),
        SemanticNumberValue { Value: < 0 } => throw new InvalidClockAmount($"Clock offset '{path}' is negative."),
        SemanticNumberValue number => number.Value,
        _ => throw new InvalidClockAmount($"Clock offset '{path}' is not numeric.")
    };

    static long DurationTicks(SemanticClockUnit unit, decimal amount, int sign)
    {
        var ticksPerUnit = unit switch
        {
            SemanticClockUnit.Hour => TimeSpan.TicksPerHour,
            SemanticClockUnit.Minute => TimeSpan.TicksPerMinute,
            _ => TimeSpan.TicksPerDay
        };
        return checked((long)(amount * ticksPerUnit * sign));
    }

    static SemanticValue Date(DateOnly date) => SemanticValue.Text(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    SemanticValue Today(SemanticClockOperand operand)
    {
        if (operand.Unit != SemanticClockUnit.Day && operand.Amount != 0)
        {
            throw new InvalidSemanticContract("'today' is offset in whole days.");
        }

        return Date(LocalDate(Instant).AddDays(operand.Amount));
    }

    SemanticValue Now(SemanticClockOperand operand) => FormatInstant(operand, Offset(operand.Unit, operand.Amount));

    SemanticValue FormatInstant(SemanticClockOperand operand, DateTimeOffset moment) =>
        operand.DateOf ? Date(LocalDate(moment)) : SemanticValue.Text(moment.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));

    DateTimeOffset Offset(SemanticClockUnit unit, double amount) => unit switch
    {
        SemanticClockUnit.Hour => Instant.AddHours(amount),
        SemanticClockUnit.Minute => Instant.AddMinutes(amount),
        _ => Instant.AddHours(24d * amount)
    };

    DateOnly LocalDate(DateTimeOffset moment) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Zone).DateTime);
}
