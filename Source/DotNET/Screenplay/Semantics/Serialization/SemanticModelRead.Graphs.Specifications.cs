// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticGraphSpecification GraphSpecification(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "graph specification");
        var state = new GraphSpecificationState(schemaVersion);
        GraphSpecificationState.Fields.Read(ref reader, state);
        Required(state.Owner is not null && state.Name is not null && !state.Given.IsDefault && !state.GivenGraphs.IsDefault && !state.ThenGraphs.IsDefault, "graph specification");
        return new(state.Owner!, state.Name!, state.Given)
        {
            GivenGraphs = state.GivenGraphs,
            WhenAppended = state.WhenAppended,
            ThenGraphs = state.ThenGraphs,
            ThenQueries = state.ThenQueries,
            Clock = state.Clock,
            GivenCaller = state.GivenCaller,
            ThenDenied = state.ThenDenied
        };
    }

    static SemanticGraphStep GraphStep(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph step");
        var state = new GraphStepState();
        GraphStepState.Fields.Read(ref reader, state);
        Required(state.Graph is not null && !state.Elements.IsDefault, "graph step");
        return new(state.Graph!, state.Elements);
    }

    static SemanticGraphElementStep GraphElementStep(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph element step");
        var state = new GraphElementStepState();
        GraphElementStepState.Fields.Read(ref reader, state);
        Required(state.Node is not null && state.Absent is not null && state.Name is not null && state.Key is not null && !state.Values.IsDefault, "graph element step");
        return new(state.Node!.Value, state.Absent!.Value, state.Name!, state.Key!, state.Values) { Target = state.Target, Identity = state.Identity };
    }

    static SemanticGraphPropertyValue GraphPropertyValue(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph property value");
        var state = new GraphPropertyValueState();
        GraphPropertyValueState.Fields.Read(ref reader, state);
        Required(state.Name is not null && state.Value is not null, "graph property value");
        return new(state.Name!, state.Value!);
    }

    static SemanticGraphQueryExpectation GraphQueryExpectation(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph query expectation");
        var state = new GraphQueryExpectationState();
        GraphQueryExpectationState.Fields.Read(ref reader, state);
        Required(state.Query is not null && state.Exactly is not null && !state.Arguments.IsDefault && !state.Rows.IsDefault, "graph query expectation");
        return new(state.Query!, state.Exactly!.Value, state.Arguments, state.Rows);
    }

    static SemanticGraphRow GraphRow(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph row");
        var state = new GraphRowState();
        GraphRowState.Fields.Read(ref reader, state);
        Required(!state.Values.IsDefault, "graph row");
        return new(state.Values);
    }

    sealed class GraphSpecificationState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<GraphSpecificationState> Fields = new FieldTable<GraphSpecificationState>("graph specification")
            .Add("owner", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.Owner = String(ref reader, property))
            .Add("name", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.Name = String(ref reader, property))
            .Add("given", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.Given = Array(ref reader, (ref Utf8JsonReader item) => SpecificationEvent(ref item, 38, false), property))
            .Add("givenGraphs", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.GivenGraphs = Array(ref reader, GraphStep, property))
            .Add("whenAppended", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.WhenAppended = Nested(ref reader, (ref Utf8JsonReader item) => SpecificationEvent(ref item, 38, false), property))
            .Add("thenGraphs", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.ThenGraphs = Array(ref reader, GraphStep, property))
            .Add("thenQueries", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.ThenQueries = Array(ref reader, GraphQueryExpectation, property))
            .Add("clock", (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.Clock = String(ref reader, property))
            .Add("givenCaller", LanguageVersion.V83.Major, (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.GivenCaller = Nested(ref reader, (ref Utf8JsonReader item) => Caller(ref item, state.SchemaVersion), property))
            .Add("thenDenied", LanguageVersion.V83.Major, (ref Utf8JsonReader reader, GraphSpecificationState state, string property) => state.ThenDenied = OnlyTrue(ref reader, property, "graph specification"));

        public SemanticCaller? GivenCaller { get; set; }

        public bool ThenDenied { get; set; }

        public string? Owner { get; set; }

        public string? Name { get; set; }

        public ImmutableArray<SemanticSpecificationEvent> Given { get; set; }

        public ImmutableArray<SemanticGraphStep> GivenGraphs { get; set; }

        public SemanticSpecificationEvent? WhenAppended { get; set; }

        public ImmutableArray<SemanticGraphStep> ThenGraphs { get; set; }

        public ImmutableArray<SemanticGraphQueryExpectation> ThenQueries { get; set; } = [];

        public string? Clock { get; set; }
    }

    sealed class GraphStepState() : ReadState(0)
    {
        public static readonly FieldTable<GraphStepState> Fields = new FieldTable<GraphStepState>("graph step")
            .Add("graph", (ref Utf8JsonReader reader, GraphStepState state, string property) => state.Graph = String(ref reader, property))
            .Add("elements", (ref Utf8JsonReader reader, GraphStepState state, string property) => state.Elements = Array(ref reader, GraphElementStep, property));

        public string? Graph { get; set; }

        public ImmutableArray<SemanticGraphElementStep> Elements { get; set; }
    }

    sealed class GraphElementStepState() : ReadState(0)
    {
        public static readonly FieldTable<GraphElementStepState> Fields = new FieldTable<GraphElementStepState>("graph element step")
            .Add("node", (ref Utf8JsonReader reader, GraphElementStepState state, string property) => state.Node = Boolean(ref reader, property))
            .Add("absent", (ref Utf8JsonReader reader, GraphElementStepState state, string property) => state.Absent = Boolean(ref reader, property))
            .Add("name", (ref Utf8JsonReader reader, GraphElementStepState state, string property) => state.Name = String(ref reader, property))
            .Add("key", (ref Utf8JsonReader reader, GraphElementStepState state, string property) => state.Key = Nested(ref reader, Value, property))
            .Add("target", (ref Utf8JsonReader reader, GraphElementStepState state, string property) => state.Target = Nested(ref reader, Value, property))
            .Add("identity", (ref Utf8JsonReader reader, GraphElementStepState state, string property) => state.Identity = Nested(ref reader, Value, property))
            .Add("values", (ref Utf8JsonReader reader, GraphElementStepState state, string property) => state.Values = Array(ref reader, GraphPropertyValue, property));

        public bool? Node { get; set; }

        public bool? Absent { get; set; }

        public string? Name { get; set; }

        public SemanticValue? Key { get; set; }

        public SemanticValue? Target { get; set; }

        public SemanticValue? Identity { get; set; }

        public ImmutableArray<SemanticGraphPropertyValue> Values { get; set; }
    }

    sealed class GraphPropertyValueState() : ReadState(0)
    {
        public static readonly FieldTable<GraphPropertyValueState> Fields = new FieldTable<GraphPropertyValueState>("graph property value")
            .Add("name", (ref Utf8JsonReader reader, GraphPropertyValueState state, string property) => state.Name = String(ref reader, property))
            .Add("value", (ref Utf8JsonReader reader, GraphPropertyValueState state, string property) => state.Value = Nested(ref reader, SemanticModelRead.Value, property));

        public string? Name { get; set; }

        public SemanticValue? Value { get; set; }
    }

    sealed class GraphQueryExpectationState() : ReadState(0)
    {
        public static readonly FieldTable<GraphQueryExpectationState> Fields = new FieldTable<GraphQueryExpectationState>("graph query expectation")
            .Add("graphQuery", (ref Utf8JsonReader reader, GraphQueryExpectationState state, string property) => state.Query = String(ref reader, property))
            .Add("exactly", (ref Utf8JsonReader reader, GraphQueryExpectationState state, string property) => state.Exactly = Boolean(ref reader, property))
            .Add("arguments", (ref Utf8JsonReader reader, GraphQueryExpectationState state, string property) => state.Arguments = Array(ref reader, GraphPropertyValue, property))
            .Add("rows", (ref Utf8JsonReader reader, GraphQueryExpectationState state, string property) => state.Rows = Array(ref reader, GraphRow, property));

        public string? Query { get; set; }

        public bool? Exactly { get; set; }

        public ImmutableArray<SemanticGraphPropertyValue> Arguments { get; set; }

        public ImmutableArray<SemanticGraphRow> Rows { get; set; }
    }

    sealed class GraphRowState() : ReadState(0)
    {
        public static readonly FieldTable<GraphRowState> Fields = new FieldTable<GraphRowState>("graph row")
            .Add("values", (ref Utf8JsonReader reader, GraphRowState state, string property) => state.Values = Array(ref reader, GraphPropertyValue, property));

        public ImmutableArray<SemanticGraphPropertyValue> Values { get; set; }
    }
}
#pragma warning restore IDE0350
