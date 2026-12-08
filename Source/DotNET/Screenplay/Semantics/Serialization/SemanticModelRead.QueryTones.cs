// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

internal static partial class SemanticModelRead
{
    static SemanticQueryTone QueryTones(ref Utf8JsonReader reader)
    {
        var state = new QueryToneState();
        QueryToneState.Fields.Read(ref reader, state);
        Required(state.Field is not null && !state.Cases.IsDefaultOrEmpty, "query tones");
        return new(state.Field!, state.Cases, state.Otherwise);
    }

    static SemanticQueryToneCase QueryToneCase(ref Utf8JsonReader reader)
    {
        var state = new QueryToneOutcomeState();
        QueryToneOutcomeState.CaseFields.Read(ref reader, state);
        Required(state.Condition is not null, "query tone case");
        return new(state.Build(), state.Condition!);
    }

    static SemanticCondition ToneCondition(ref Utf8JsonReader reader) => Condition(ref reader, LanguageVersion.V63.Major);

    static SemanticQueryToneOutcome QueryToneOtherwise(ref Utf8JsonReader reader)
    {
        var state = new QueryToneOutcomeState();
        QueryToneOutcomeState.OutcomeFields.Read(ref reader, state);
        return state.Build();
    }

    sealed class QueryToneState() : ReadState(LanguageVersion.V63.Major)
    {
        public static readonly FieldTable<QueryToneState> Fields = new FieldTable<QueryToneState>("query tones")
            .Add("field", (ref Utf8JsonReader reader, QueryToneState state, string property) => state.Field = String(ref reader, property))
            .Add("cases", (ref Utf8JsonReader reader, QueryToneState state, string property) => state.Cases = Array(ref reader, QueryToneCase, property))
            .Add("otherwise", (ref Utf8JsonReader reader, QueryToneState state, string property) => state.Otherwise = Nested(ref reader, QueryToneOtherwise, property));

        public string? Field { get; set; }

        public ImmutableArray<SemanticQueryToneCase> Cases { get; set; }

        public SemanticQueryToneOutcome? Otherwise { get; set; }
    }

    sealed class QueryToneOutcomeState() : ReadState(LanguageVersion.V63.Major)
    {
        public static readonly FieldTable<QueryToneOutcomeState> OutcomeFields = Outcome("query tone fallback");

        public static readonly FieldTable<QueryToneOutcomeState> CaseFields = Outcome("query tone case")
            .Add("condition", (ref Utf8JsonReader reader, QueryToneOutcomeState state, string property) => state.Condition = Nested(ref reader, ToneCondition, property));

        public string? Tone { get; set; }

        public string? Label { get; set; }

        public SemanticCondition? Condition { get; set; }

        public SemanticQueryToneOutcome Build()
        {
            Required(Tone is not null && Label is not null, "query tone outcome");
            return new(Tone!, Label!);
        }

        static FieldTable<QueryToneOutcomeState> Outcome(string label) => new FieldTable<QueryToneOutcomeState>(label)
            .Add("tone", (ref Utf8JsonReader reader, QueryToneOutcomeState state, string property) => state.Tone = String(ref reader, property))
            .Add("label", (ref Utf8JsonReader reader, QueryToneOutcomeState state, string property) => state.Label = String(ref reader, property));
    }
}
