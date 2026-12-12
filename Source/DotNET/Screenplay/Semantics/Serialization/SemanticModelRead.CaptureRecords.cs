// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

internal static partial class SemanticModelRead
{
    internal static SemanticSpecificationCapture SpecificationCapture(ref Utf8JsonReader reader)
    {
        Object(ref reader, "specification capture");
        var seen = NewSeen();
        SemanticId capture = default;
        SemanticCaptureRecord? record = null;
        while (NextProperty(ref reader, seen, "specification capture") is { } property)
        {
            switch (property)
            {
                case "capture": capture = SemanticId.Parse(String(ref reader, property)); break;
                case "record": RequiredToken(ref reader, JsonTokenType.StartObject, property); record = CaptureRecord(ref reader); break;
                default: throw Unknown(property, "specification capture");
            }
        }

        Required(capture.IsSet && record is not null, "specification capture");
        return new(capture, record!);
    }

    internal static SemanticCaptureRecord CaptureRecord(ref Utf8JsonReader reader)
    {
        var seen = NewSeen();
        ImmutableArray<SemanticCaptureField> fields = default;
        while (NextProperty(ref reader, seen, "capture record") is { } property)
        {
            switch (property)
            {
                case "fields": fields = Array(ref reader, CaptureField, property); break;
                default: throw Unknown(property, "capture record");
            }
        }

        Required(!fields.IsDefault, "capture record");
        return new(fields);
    }

    internal static SemanticCaptureRecord CaptureRecordElement(ref Utf8JsonReader reader)
    {
        Object(ref reader, "capture record");
        return CaptureRecord(ref reader);
    }

    internal static SemanticCaptureField CaptureField(ref Utf8JsonReader reader)
    {
        Object(ref reader, "capture record field");
        var seen = NewSeen();
        string? name = null;
        SemanticCaptureFieldKind? kind = null;
        SemanticValue? value = null;
        SemanticCaptureRecord? record = null;
        ImmutableArray<SemanticCaptureRecord> records = default;
        while (NextProperty(ref reader, seen, "capture record field") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "kind": kind = ParseCaptureFieldKind(String(ref reader, property)); break;
                case "value": value = Nested(ref reader, Value, property); break;
                case "record": record = Nested(ref reader, CaptureRecord, property); break;
                case "records": records = Array(ref reader, CaptureRecordElement, property); break;
                default: throw Unknown(property, "capture record field");
            }
        }

        Required(name is not null, "capture record field");
        Required(HasCaptureFieldPayload(kind, value, record, records), "capture record field");
        return new(name!, kind!.Value) { Value = value, Record = record, Records = EmptyIfMissing(records) };
    }

    static bool HasCaptureFieldPayload(
        SemanticCaptureFieldKind? kind,
        SemanticValue? value,
        SemanticCaptureRecord? record,
        ImmutableArray<SemanticCaptureRecord> records) => (kind, value, record, records.IsDefault) is
            (SemanticCaptureFieldKind.Value, not null, null, true) or
            (SemanticCaptureFieldKind.Record, null, not null, true) or
            (SemanticCaptureFieldKind.Records, null, null, false);

    static ImmutableArray<SemanticCaptureRecord> EmptyIfMissing(ImmutableArray<SemanticCaptureRecord> records) => records.IsDefault ? [] : records;

    internal static SemanticCaptureFieldKind ParseCaptureFieldKind(string value) => value switch
    {
        "value" => SemanticCaptureFieldKind.Value,
        "record" => SemanticCaptureFieldKind.Record,
        "records" => SemanticCaptureFieldKind.Records,
        _ => throw DiscriminatorError(value, "capture record field kind")
    };
}
