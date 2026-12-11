// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Semantics;

internal static class SemanticIntervalContract
{
    internal static string? Problem(
        SemanticConstraintTarget target,
        SemanticConstraintBuffer? buffer,
        IReadOnlyDictionary<SemanticId, SemanticProperty> properties,
        Func<SemanticTypeReference, SemanticPrimitiveType> primitive)
    {
        if (target.Interval is not { } interval || (interval.End is null) == (interval.Length is null))
            return "must specify an interval start and exactly one end or length";

        var start = RequiredPrimitive(interval.Start);
        if (start is not (SemanticPrimitiveType.Date or SemanticPrimitiveType.DateTime))
            return "must start at a required Date or DateTime property";

        if (interval.End is { } end && RequiredPrimitive(end) != start)
            return "must end at a required property of the same primitive type as the start";

        if (interval.Length is { } length && !ValidLength(length, start, RequiredPrimitive))
            return "must have a positive literal length or required Int length property, using days for Date intervals";

        if (target.Properties.Distinct().Count() != target.Properties.Length || target.Properties.Any(property => RequiredPrimitive(property) == SemanticPrimitiveType.Unknown))
            return "must name distinct required scalar scope properties";

        if (buffer is not null && ((buffer.Before is null && buffer.After is null) ||
            !ValidBuffer(buffer.Before, start) || !ValidBuffer(buffer.After, start)))
        {
            return "must supply positive literal buffers, using days for Date intervals";
        }

        return null;

        SemanticPrimitiveType RequiredPrimitive(SemanticId id) =>
            properties.TryGetValue(id, out var property) && property.Type is { IsCollection: false, IsOptional: false }
                ? primitive(property.Type)
                : SemanticPrimitiveType.Unknown;
    }

    internal static SemanticPrimitiveType[] Shape(SemanticConstraintTarget target, IReadOnlyDictionary<SemanticId, SemanticProperty> properties, Func<SemanticTypeReference, SemanticPrimitiveType> primitive) =>
        [primitive(properties[target.Interval!.Start].Type), .. target.Properties.Select(property => primitive(properties[property].Type))];

    static bool ValidLength(SemanticIntervalLength length, SemanticPrimitiveType start, Func<SemanticId, SemanticPrimitiveType> primitive) =>
        ValidUnit(length.Unit, start) && (length.Property is { } property
            ? length.Amount is null && primitive(property) == SemanticPrimitiveType.WholeNumber
            : length.Amount is > 0);

    static bool ValidBuffer(SemanticIntervalLength? buffer, SemanticPrimitiveType start) =>
        buffer is null || (buffer is { Property: null, Amount: > 0 } && ValidUnit(buffer.Unit, start));

    static bool ValidUnit(SemanticClockUnit unit, SemanticPrimitiveType start) =>
        Enum.IsDefined(unit) && (start != SemanticPrimitiveType.Date || unit == SemanticClockUnit.Day);
}
