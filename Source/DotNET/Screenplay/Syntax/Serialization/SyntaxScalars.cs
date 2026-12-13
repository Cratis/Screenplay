// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Screenplay.Syntax.Serialization;

internal static class SyntaxScalars
{
    internal const string TimePattern = "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9](\\.[0-9]{1,7})?$";

    static readonly string[] _intervalUnits = ["minute", "minutes", "hour", "hours", "day", "days"];

    internal static object Read(JsonElement value, Type type, string path)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(IntervalBuffer)) return ReadIntervalBuffer(value, path);
        if (type == typeof(SourceOptions)) return ReadSourceOptions(value, path);
        if (type == typeof(object)) return SyntaxLiterals.Read(value, path);

        return ReadPrimitive(value, type) ?? throw new InvalidSyntaxJson($"{path}: expected {type.Name}, received {value.ValueKind}.");
    }

    internal static object Write(object value, Type type, string path)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(IntervalBuffer) && value is IntervalBuffer buffer)
        {
            return new Dictionary<string, object?> { ["amount"] = buffer.Amount, ["unit"] = buffer.Unit };
        }

        if (type == typeof(SourceOptions) && value is SourceOptions source && Enum.IsDefined(source.NumericMode))
        {
            return new Dictionary<string, object?> { ["numericMode"] = source.NumericMode == NumericMode.Exact ? "exact" : "legacy" };
        }

        if (type == typeof(object)) return SyntaxLiterals.Write(value, path);
        if (type.IsEnum && Enum.IsDefined(type, value)) return value.ToString()!;

        return WritePrimitive(value) ?? throw new InvalidSyntaxJson($"{path}: unsupported {type.Name} value '{value}'.");
    }

    static IntervalBuffer ReadIntervalBuffer(JsonElement value, string path)
    {
        if (HasPropertyCount(value, 2) && ReadIntervalAmount(value) is { } amount && ReadIntervalUnit(value) is { } unit)
        {
            return new IntervalBuffer(amount, unit);
        }

        throw new InvalidSyntaxJson($"{path}: an interval buffer requires a positive integer amount and a minute, hour or day unit.");
    }

    static int? ReadIntervalAmount(JsonElement value) =>
        value.TryGetProperty("amount", out var amount) && amount.ValueKind == JsonValueKind.Number && amount.TryGetInt32(out var count) && count > 0
            ? count
            : null;

    static string? ReadIntervalUnit(JsonElement value)
    {
        if (!value.TryGetProperty("unit", out var unit) || unit.ValueKind != JsonValueKind.String) return null;
        var text = unit.GetString();
        return _intervalUnits.Contains(text, StringComparer.Ordinal) ? text : null;
    }

    static SourceOptions ReadSourceOptions(JsonElement value, string path)
    {
        if (!HasPropertyCount(value, 1) || !value.TryGetProperty("numericMode", out var mode) || mode.ValueKind != JsonValueKind.String)
        {
            throw new InvalidSyntaxJson($"{path}: source options require exactly one string numericMode.");
        }

        return mode.GetString() switch
        {
            "legacy" => SourceOptions.Legacy,
            "exact" => SourceOptions.Exact,
            _ => throw new InvalidSyntaxJson($"{path}: unknown source numeric mode.")
        };
    }

    static bool HasPropertyCount(JsonElement value, int count) => value.ValueKind == JsonValueKind.Object && value.EnumerateObject().Count() == count;

    static object? ReadPrimitive(JsonElement value, Type type) => value.ValueKind switch
    {
        JsonValueKind.String => ReadText(value, type),
        JsonValueKind.Number => ReadNumber(value, type),
        JsonValueKind.True or JsonValueKind.False when type == typeof(bool) => value.GetBoolean(),
        _ => null
    };

    static object? ReadText(JsonElement value, Type type)
    {
        if (type == typeof(string)) return value.GetString()!;
        if (type.IsEnum && Enum.GetNames(type).Contains(value.GetString(), StringComparer.Ordinal)) return Enum.Parse(type, value.GetString()!, false);
        if (type == typeof(TimeOnly) && TimeOnly.TryParseExact(value.GetString(), ["HH:mm:ss", "HH:mm:ss.FFFFFFF"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return time;
        return null;
    }

    static object? ReadNumber(JsonElement value, Type type)
    {
        if (type == typeof(int) && value.TryGetInt32(out var integer)) return integer;
        if (type == typeof(uint) && value.TryGetUInt32(out var unsignedInteger)) return unsignedInteger;
        if (type == typeof(double) && value.TryGetDouble(out var number)) return number;
        return null;
    }

    static object? WritePrimitive(object value) => value switch
    {
        TimeOnly time => time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture),
        string or bool or int or uint => value,
        double number when double.IsFinite(number) => number,
        _ => null
    };
}
