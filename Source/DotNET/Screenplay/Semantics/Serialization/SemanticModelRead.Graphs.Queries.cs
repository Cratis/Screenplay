// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticGraphQuery GraphQuery(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "graph query");
        var state = new GraphQueryState(schemaVersion);
        GraphQueryState.Fields.Read(ref reader, state);
        Required(state.HasQueryContract && state.HasQueryBody, "graph query");
        return new(state.Name!, state.Graph!, state.ReadModel!.Value, state.Cardinality!.Value, state.Delivery!.Value, state.Arguments, state.Matches, state.Conditions, state.Returns) { Authorization = state.Authorization, Collects = state.Collects, Id = state.Id, DeclaringSlice = state.DeclaringSlice };
    }

    static SemanticGraphQueryArgument GraphQueryArgument(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph query argument");
        var state = new GraphQueryArgumentState();
        GraphQueryArgumentState.Fields.Read(ref reader, state);
        Required(state.Name is not null && state.Type is not null && state.Key is not null, "graph query argument");
        return new(state.Name!, state.Type!, state.Key!.Value);
    }

    static SemanticGraphMatch GraphMatch(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph match");
        var state = new GraphMatchState();
        GraphMatchState.Fields.Read(ref reader, state);
        Required(state.Optional is not null && state.Start is not null && !state.Hops.IsDefault, "graph match");
        return new(state.Optional!.Value, state.Start!, state.Hops);
    }

    static SemanticGraphPatternNode GraphPatternNode(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph pattern node");
        var state = new GraphPatternNodeState();
        GraphPatternNodeState.Fields.Read(ref reader, state);
        Required(state.Label is not null, "graph pattern node");
        return new(state.Alias, state.Label!);
    }

    static SemanticGraphHop GraphHop(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph hop");
        var state = new GraphHopState();
        GraphHopState.Fields.Read(ref reader, state);
        Required(state.Type is not null && state.Outgoing is not null && state.Node is not null, "graph hop");
        return new(state.Alias, state.Type!, state.Outgoing!.Value, state.Node!);
    }

    static SemanticGraphCondition GraphCondition(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph condition");
        var state = new GraphConditionState();
        GraphConditionState.Fields.Read(ref reader, state);
        Required(state.Alias is not null && state.Name is not null, "graph condition");
        return new(state.Alias!, state.Name!) { Argument = state.Argument, Literal = state.Literal };
    }

    static SemanticGraphReturn GraphReturn(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph return");
        var state = new GraphReturnState();
        GraphReturnState.Fields.Read(ref reader, state);
        Required(state.Target is not null && state.Alias is not null && state.Source is not null, "graph return");
        return new(state.Target!.Value, state.Alias!, state.Source!);
    }

    sealed class GraphQueryState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<GraphQueryState> Fields = new FieldTable<GraphQueryState>("graph query")
            .Add("name", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Name = String(ref reader, property))
            .Add("graph", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Graph = String(ref reader, property))
            .Add("readModel", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.ReadModel = Identifier(ref reader, property))
            .Add("cardinality", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Cardinality = ParseQueryCardinality(String(ref reader, property)))
            .Add("delivery", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Delivery = ParseQueryDelivery(String(ref reader, property)))
            .Add("arguments", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Arguments = Array(ref reader, GraphQueryArgument, property))
            .Add("matches", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Matches = Array(ref reader, GraphMatch, property))
            .Add("conditions", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Conditions = Array(ref reader, GraphCondition, property))
            .Add("returns", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Returns = Array(ref reader, GraphReturn, property))
            .Add("collects", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Collects = Array(ref reader, GraphCollect, property))
            .Add("authorization", (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Authorization = Nested(ref reader, SemanticModelRead.Authorization, property))
            .Add("id", LanguageVersion.V79.Major, (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.Id = Identifier(ref reader, property))
            .Add("declaringSlice", LanguageVersion.V79.Major, (ref Utf8JsonReader reader, GraphQueryState state, string property) => state.DeclaringSlice = Identifier(ref reader, property));

        public string? Name { get; set; }

        public string? Graph { get; set; }

        public SemanticId? ReadModel { get; set; }

        public SemanticQueryCardinality? Cardinality { get; set; }

        public SemanticQueryDelivery? Delivery { get; set; }

        public ImmutableArray<SemanticGraphQueryArgument> Arguments { get; set; }

        public ImmutableArray<SemanticGraphMatch> Matches { get; set; }

        public ImmutableArray<SemanticGraphCondition> Conditions { get; set; }

        public ImmutableArray<SemanticGraphReturn> Returns { get; set; }

        public ImmutableArray<SemanticGraphCollect> Collects { get; set; } = [];

        public SemanticAuthorization? Authorization { get; set; }

        public SemanticId? Id { get; set; }

        public SemanticId? DeclaringSlice { get; set; }

        public bool HasQueryContract => Name is not null && Graph is not null && ReadModel is not null && Cardinality is not null && Delivery is not null;

        public bool HasQueryBody => !Arguments.IsDefault && !Matches.IsDefault && !Conditions.IsDefault && !Returns.IsDefault;
    }

    sealed class GraphQueryArgumentState() : ReadState(0)
    {
        public static readonly FieldTable<GraphQueryArgumentState> Fields = new FieldTable<GraphQueryArgumentState>("graph query argument")
            .Add("name", (ref Utf8JsonReader reader, GraphQueryArgumentState state, string property) => state.Name = String(ref reader, property))
            .Add("type", (ref Utf8JsonReader reader, GraphQueryArgumentState state, string property) => state.Type = Nested(ref reader, TypeReference, property))
            .Add("key", (ref Utf8JsonReader reader, GraphQueryArgumentState state, string property) => state.Key = Boolean(ref reader, property));

        public string? Name { get; set; }

        public SemanticTypeReference? Type { get; set; }

        public bool? Key { get; set; }
    }

    sealed class GraphMatchState() : ReadState(0)
    {
        public static readonly FieldTable<GraphMatchState> Fields = new FieldTable<GraphMatchState>("graph match")
            .Add("optional", (ref Utf8JsonReader reader, GraphMatchState state, string property) => state.Optional = Boolean(ref reader, property))
            .Add("start", (ref Utf8JsonReader reader, GraphMatchState state, string property) => state.Start = Nested(ref reader, GraphPatternNode, property))
            .Add("hops", (ref Utf8JsonReader reader, GraphMatchState state, string property) => state.Hops = Array(ref reader, GraphHop, property));

        public bool? Optional { get; set; }

        public SemanticGraphPatternNode? Start { get; set; }

        public ImmutableArray<SemanticGraphHop> Hops { get; set; }
    }

    sealed class GraphPatternNodeState() : ReadState(0)
    {
        public static readonly FieldTable<GraphPatternNodeState> Fields = new FieldTable<GraphPatternNodeState>("graph pattern node")
            .Add("alias", (ref Utf8JsonReader reader, GraphPatternNodeState state, string property) => state.Alias = String(ref reader, property))
            .Add("label", (ref Utf8JsonReader reader, GraphPatternNodeState state, string property) => state.Label = String(ref reader, property));

        public string? Alias { get; set; }

        public string? Label { get; set; }
    }

    sealed class GraphHopState() : ReadState(0)
    {
        public static readonly FieldTable<GraphHopState> Fields = new FieldTable<GraphHopState>("graph hop")
            .Add("alias", (ref Utf8JsonReader reader, GraphHopState state, string property) => state.Alias = String(ref reader, property))
            .Add("type", (ref Utf8JsonReader reader, GraphHopState state, string property) => state.Type = String(ref reader, property))
            .Add("outgoing", (ref Utf8JsonReader reader, GraphHopState state, string property) => state.Outgoing = Boolean(ref reader, property))
            .Add("node", (ref Utf8JsonReader reader, GraphHopState state, string property) => state.Node = Nested(ref reader, GraphPatternNode, property));

        public string? Alias { get; set; }

        public string? Type { get; set; }

        public bool? Outgoing { get; set; }

        public SemanticGraphPatternNode? Node { get; set; }
    }

    sealed class GraphConditionState() : ReadState(0)
    {
        public static readonly FieldTable<GraphConditionState> Fields = new FieldTable<GraphConditionState>("graph condition")
            .Add("alias", (ref Utf8JsonReader reader, GraphConditionState state, string property) => state.Alias = String(ref reader, property))
            .Add("name", (ref Utf8JsonReader reader, GraphConditionState state, string property) => state.Name = String(ref reader, property))
            .Add("argument", (ref Utf8JsonReader reader, GraphConditionState state, string property) => state.Argument = String(ref reader, property))
            .Add("literal", (ref Utf8JsonReader reader, GraphConditionState state, string property) => state.Literal = Nested(ref reader, Value, property));

        public string? Alias { get; set; }

        public string? Name { get; set; }

        public string? Argument { get; set; }

        public SemanticValue? Literal { get; set; }
    }

    sealed class GraphReturnState() : ReadState(0)
    {
        public static readonly FieldTable<GraphReturnState> Fields = new FieldTable<GraphReturnState>("graph return")
            .Add("property", (ref Utf8JsonReader reader, GraphReturnState state, string property) => state.Target = Identifier(ref reader, property))
            .Add("alias", (ref Utf8JsonReader reader, GraphReturnState state, string property) => state.Alias = String(ref reader, property))
            .Add("source", (ref Utf8JsonReader reader, GraphReturnState state, string property) => state.Source = String(ref reader, property));

        public SemanticId? Target { get; set; }

        public string? Alias { get; set; }

        public string? Source { get; set; }
    }
}
#pragma warning restore IDE0350
