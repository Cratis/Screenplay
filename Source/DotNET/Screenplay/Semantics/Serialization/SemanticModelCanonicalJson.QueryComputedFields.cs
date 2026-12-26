// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

public static partial class SemanticModelCanonicalJson
{
    static void WriteQueryComputedField(Utf8JsonWriter writer, SemanticQueryComputedField field)
    {
        writer.WriteStartObject();
        CanonicalJson.WriteString(writer, "field", field.Field);
        WriteQueryDateOperand(writer, "from", field.From);
        WriteQueryDateOperand(writer, "to", field.To);
        writer.WriteEndObject();
    }

    static void WriteQueryDateOperand(Utf8JsonWriter writer, string name, SemanticQueryDateOperand operand)
    {
        writer.WriteStartObject(name);
        if (operand.Property is { } property) writer.WriteString("property", property.ToString());
        else writer.WriteString("clock", "today");
        writer.WriteEndObject();
    }
}
