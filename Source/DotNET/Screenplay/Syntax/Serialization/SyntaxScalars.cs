// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Screenplay.Syntax.Serialization;

internal static class SyntaxScalars
{
    internal const string TimePattern = "^([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9](\\.[0-9]{1,7})?$";

    internal static object Read(JsonElement value, Type type, string path)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(IntervalBuffer))
        {
            if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Count() != 2 ||
                !value.TryGetProperty("amount", out var amount) || amount.ValueKind != JsonValueKind.Number ||
                !amount.TryGetInt32(out var count) || count < 1 || !value.TryGetProperty("unit", out var unit) ||
                unit.ValueKind != JsonValueKind.String || unit.GetString() is not ("minute" or "minutes" or "hour" or "hours" or "day" or "days"))
            {
                throw new InvalidSyntaxJson($"{path}: an interval buffer requires a positive integer amount and a minute, hour or day unit.");
            }

            return new IntervalBuffer(count, unit.GetString()!);
        }

        if (type == typeof(SourceOptions))
        {
            if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Count() != 1 ||
                !value.TryGetProperty("numericMode", out var mode) || mode.ValueKind != JsonValueKind.String)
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

        if (type == typeof(string) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()!;
        }

        if (type == typeof(bool) && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        if (type == typeof(int) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var integer))
        {
            return integer;
        }

        if (type == typeof(uint) && value.ValueKind == JsonValueKind.Number && value.TryGetUInt32(out var unsignedInteger))
        {
            return unsignedInteger;
        }

        if (type == typeof(double) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
        {
            return number;
        }

        if (type.IsEnum && value.ValueKind == JsonValueKind.String && Enum.GetNames(type).Contains(value.GetString(), StringComparer.Ordinal))
        {
            return Enum.Parse(type, value.GetString()!, false);
        }

        if (type == typeof(TimeOnly) && value.ValueKind == JsonValueKind.String &&
            TimeOnly.TryParseExact(value.GetString(), ["HH:mm:ss", "HH:mm:ss.FFFFFFF"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            return time;
        }

        if (type == typeof(object))
        {
            return SyntaxLiterals.Read(value, path);
        }

        throw new InvalidSyntaxJson($"{path}: expected {type.Name}, received {value.ValueKind}.");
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

        if (type == typeof(object))
        {
            return SyntaxLiterals.Write(value, path);
        }

        if (type.IsEnum && Enum.IsDefined(type, value))
        {
            return value.ToString()!;
        }

        if (value is TimeOnly time)
        {
            return time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
        }

        if (value is string or bool or int or uint)
        {
            return value;
        }

        if (value is double number && double.IsFinite(number))
        {
            return number;
        }

        throw new InvalidSyntaxJson($"{path}: unsupported {type.Name} value '{value}'.");
    }
}
