// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

internal static partial class SemanticModelRead
{
    static SemanticQueryComputedField QueryComputedField(ref Utf8JsonReader reader)
    {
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
            .Add("field", (ref reader, state, property) => state.Field = String(ref reader, property))
            .Add("from", (ref reader, state, property) => state.From = Nested(ref reader, QueryDateOperand, property))
            .Add("to", (ref reader, state, property) => state.To = Nested(ref reader, QueryDateOperand, property));

        public string? Field { get; set; }

        public SemanticQueryDateOperand? From { get; set; }

        public SemanticQueryDateOperand? To { get; set; }
    }

    sealed class QueryDateOperandState() : ReadState(EsmSchemaV91Support.Language.Major)
    {
        public static readonly FieldTable<QueryDateOperandState> Fields = new FieldTable<QueryDateOperandState>("computed query field date")
            .Add("property", (ref reader, state, property) => state.Property = Identifier(ref reader, property))
            .Add("clock", (ref reader, state, property) => state.Clock = String(ref reader, property));

        public SemanticId? Property { get; set; }

        public string? Clock { get; set; }
    }
}
