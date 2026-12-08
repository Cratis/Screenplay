// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

public static partial class SemanticModelCanonicalJson
{
    static void WriteQueryTones(Utf8JsonWriter writer, SemanticQueryTone tone)
    {
        writer.WriteStartObject("tones");
        CanonicalJson.WriteString(writer, "field", tone.Field);
        WriteArray(writer, "cases", tone.Cases, WriteToneCase);
        if (tone.Otherwise is { } fallback)
        {
            writer.WriteStartObject("otherwise");
            WriteToneOutcome(writer, fallback);
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }

    static void WriteToneCase(Utf8JsonWriter writer, SemanticQueryToneCase @case)
    {
        writer.WriteStartObject();
        WriteToneOutcome(writer, @case.Outcome);
        writer.WritePropertyName("condition");
        WriteCondition(writer, @case.Condition);
        writer.WriteEndObject();
    }

    static void WriteToneOutcome(Utf8JsonWriter writer, SemanticQueryToneOutcome outcome)
    {
        writer.WriteString("tone", outcome.Tone);
        CanonicalJson.WriteString(writer, "label", outcome.Label);
    }
}
