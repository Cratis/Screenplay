// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticQueryComputedField QueryComputedField(ref Utf8JsonReader reader)
    {
        Object(ref reader, "computed query field");
        var state = new QueryComputedFieldState();
        QueryComputedFieldState.Fields.Read(ref reader, state);
        Required(state.Field is not null && state.From is not null && state.To is not null, "computed query field");
        return new(state.Field!, state.From!, state.To!);
    }

    static SemanticQueryDateOperand QueryDateOperand(ref Utf8JsonReader reader)
    {
        var state = new QueryDateOperandState();
        QueryDateOperandState.Fields.Read(ref reader, state);

        // Absence never means 'today', so a truncated operand cannot silently change what the field counts.
        if ((state.Property is null) == (state.Clock is null))
            throw Malformed("computed query field date", "either a property or a clock");
        if (state.Clock is not null and not "today")
            throw Malformed("computed query field clock", "today");
        return new(state.Property);
    }

    sealed class QueryComputedFieldState() : ReadState(EsmSchemaV91Support.Language.Major)
    {
        public static readonly FieldTable<QueryComputedFieldState> Fields = new FieldTable<QueryComputedFieldState>("computed query field")
            .Add("field", (ref Utf8JsonReader reader, QueryComputedFieldState state, string property) => state.Field = String(ref reader, property))
            .Add("from", (ref Utf8JsonReader reader, QueryComputedFieldState state, string property) => state.From = Nested(ref reader, QueryDateOperand, property))
            .Add("to", (ref Utf8JsonReader reader, QueryComputedFieldState state, string property) => state.To = Nested(ref reader, QueryDateOperand, property));

        public string? Field { get; set; }

        public SemanticQueryDateOperand? From { get; set; }

        public SemanticQueryDateOperand? To { get; set; }
    }

    sealed class QueryDateOperandState() : ReadState(EsmSchemaV91Support.Language.Major)
    {
        public static readonly FieldTable<QueryDateOperandState> Fields = new FieldTable<QueryDateOperandState>("computed query field date")
            .Add("property", (ref Utf8JsonReader reader, QueryDateOperandState state, string property) => state.Property = Identifier(ref reader, property))
            .Add("clock", (ref Utf8JsonReader reader, QueryDateOperandState state, string property) => state.Clock = String(ref reader, property));

        public SemanticId? Property { get; set; }

        public string? Clock { get; set; }
    }
}
#pragma warning restore IDE0350
