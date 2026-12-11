// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

internal static partial class SemanticModelRead
{
    internal static SemanticConstraint Constraint(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "constraint");
        var seen = NewSeen();
        string? name = null;
        SemanticConstraintKind? kind = null;
        SemanticConstraintScope? scope = null;
        ImmutableArray<SemanticConstraintTarget> targets = default;
        ImmutableArray<SemanticId> releasedBy = default;
        bool? ignoreCasing = null;
        string? message = null;
        var messageRead = false;
        SemanticConstraintBuffer? buffer = null;
        while (NextProperty(ref reader, seen, "constraint") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "kind": kind = ParseConstraintKind(String(ref reader, property)); break;
                case "scope": scope = ParseConstraintScope(String(ref reader, property)); break;
                case "targets": targets = Array(ref reader, ReadTarget, property); break;
                case "releasedBy": releasedBy = Array(ref reader, SemanticIdElement, property); break;
                case "ignoreCasing": ignoreCasing = Boolean(ref reader, property); break;
                case "message": messageRead = true; message = NullableString(ref reader, property); break;
                case "buffer" when schemaVersion >= 73: buffer = ConstraintBuffer(ref reader); break;
                default: throw Unknown(property, "constraint");
            }
        }

        Required(
            name is not null && kind is not null && scope is not null && !targets.IsDefault && !releasedBy.IsDefault &&
            ignoreCasing is not null && messageRead,
            "constraint");
        if (schemaVersion < 73 && kind == SemanticConstraintKind.NonOverlappingInterval)
            throw new InvalidSemanticContract("Interval constraints need ESM v73 or later.");
        return new(name!, kind!.Value, scope!.Value, targets, releasedBy, ignoreCasing!.Value, message) { Buffer = buffer };

        SemanticConstraintTarget ReadTarget(ref Utf8JsonReader item) => ConstraintTarget(ref item, schemaVersion);
    }

    internal static SemanticConstraintTarget ConstraintTarget(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "constraint target");
        var seen = NewSeen();
        SemanticId eventContract = default;
        ImmutableArray<SemanticId> properties = default;
        SemanticConstraintInterval? interval = null;
        while (NextProperty(ref reader, seen, "constraint target") is { } property)
        {
            switch (property)
            {
                case "eventContract": eventContract = SemanticId.Parse(String(ref reader, property)); break;
                case "properties": properties = Array(ref reader, SemanticIdElement, property); break;
                case "interval" when schemaVersion >= 73: interval = ConstraintInterval(ref reader); break;
                default: throw Unknown(property, "constraint target");
            }
        }

        Required(eventContract.IsSet && !properties.IsDefault, "constraint target");
        return new(eventContract, properties) { Interval = interval };
    }

    internal static SemanticId SemanticIdElement(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw Malformed("semantic identity array element", "a string");
        }

        return SemanticId.Parse(CanonicalJson.RequireNfc(reader.GetString()!, "semantic identity array element"));
    }

    internal static SemanticConstraintKind ParseConstraintKind(string value) => value switch
    {
        "uniquePropertyValue" => SemanticConstraintKind.UniquePropertyValue,
        "nonOverlappingInterval" => SemanticConstraintKind.NonOverlappingInterval,
        "uniqueEventOccurrence" => SemanticConstraintKind.UniqueEventOccurrence,
        _ => throw DiscriminatorError(value, "constraint kind")
    };

    internal static SemanticConstraintScope ParseConstraintScope(string value) => value switch
    {
        "eventSequence" => SemanticConstraintScope.EventSequence,
        _ => throw DiscriminatorError(value, "constraint scope")
    };

    static SemanticConstraintInterval ConstraintInterval(ref Utf8JsonReader reader)
    {
        RequiredToken(ref reader, JsonTokenType.StartObject, "constraint interval");
        var seen = NewSeen();
        SemanticId start = default;
        SemanticId? end = null;
        SemanticIntervalLength? length = null;
        while (NextProperty(ref reader, seen, "constraint interval") is { } property)
        {
            switch (property)
            {
                case "start": start = SemanticId.Parse(String(ref reader, property)); break;
                case "end": end = SemanticId.Parse(String(ref reader, property)); break;
                case "length": length = IntervalLength(ref reader); break;
                default: throw Unknown(property, "constraint interval");
            }
        }

        Required(start.IsSet && (end is null) != (length is null), "constraint interval");
        return new(start, end, length);
    }

    static SemanticConstraintBuffer ConstraintBuffer(ref Utf8JsonReader reader)
    {
        RequiredToken(ref reader, JsonTokenType.StartObject, "constraint buffer");
        var seen = NewSeen();
        SemanticIntervalLength? before = null;
        SemanticIntervalLength? after = null;
        while (NextProperty(ref reader, seen, "constraint buffer") is { } property)
        {
            switch (property)
            {
                case "before": before = IntervalLength(ref reader); break;
                case "after": after = IntervalLength(ref reader); break;
                default: throw Unknown(property, "constraint buffer");
            }
        }

        Required((before is not null || after is not null) && before?.Property is null && after?.Property is null, "constraint buffer");
        return new(before, after);
    }

    static SemanticIntervalLength IntervalLength(ref Utf8JsonReader reader)
    {
        RequiredToken(ref reader, JsonTokenType.StartObject, "interval length");
        var seen = NewSeen();
        int? amount = null;
        SemanticId? amountProperty = null;
        SemanticClockUnit? unit = null;
        while (NextProperty(ref reader, seen, "interval length") is { } property)
        {
            switch (property)
            {
                case "amount": amount = Int32(ref reader, property); break;
                case "property": amountProperty = SemanticId.Parse(String(ref reader, property)); break;
                case "unit": unit = ClockUnit(String(ref reader, property)); break;
                default: throw Unknown(property, "interval length");
            }
        }

        Required(unit is not null && ((amount is > 0 && amountProperty is null) || (amount is null && amountProperty is not null)), "interval length");
        return new(amount, amountProperty, unit!.Value);
    }
}
