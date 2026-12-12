// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticGraphProjection GraphProjection(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph projection");
        var state = new GraphProjectionState();
        GraphProjectionState.Fields.Read(ref reader, state);
        Required(state.Name is not null && state.Graph is not null && !state.Nodes.IsDefault && !state.Edges.IsDefault, "graph projection");
        return new(state.Name!, state.Graph!, state.Nodes, state.Edges) { DeclaringSlice = state.DeclaringSlice };
    }

    static SemanticGraphElementHandlers GraphElementHandlers(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph element handlers");
        var state = new GraphElementHandlersState();
        GraphElementHandlersState.Fields.Read(ref reader, state);
        Required(state.Name is not null && !state.Handlers.IsDefault, "graph element handlers");
        return new(state.Name!, state.Handlers);
    }

    static SemanticGraphHandler GraphHandler(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph handler");
        var state = new GraphHandlerState();
        GraphHandlerState.Fields.Read(ref reader, state);
        Required(state.Event.IsSet && !state.Mappings.IsDefault, "graph handler");
        return new(state.Event, state.Mappings) { Key = state.Key, Source = state.Source, Target = state.Target, Identity = state.Identity, ForEach = state.ForEach, Removes = state.Removes, Detach = state.Detach };
    }

    static SemanticGraphMapping GraphMapping(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph mapping");
        var state = new GraphMappingState();
        GraphMappingState.Fields.Read(ref reader, state);
        Required(state.Name is not null && state.Operation is not null, "graph mapping");
        return new(state.Name!, state.Operation!.Value, state.Source) { Factor = state.Factor };
    }

    sealed class GraphProjectionState() : ReadState(0)
    {
        public static readonly FieldTable<GraphProjectionState> Fields = new FieldTable<GraphProjectionState>("graph projection")
            .Add("name", (ref Utf8JsonReader reader, GraphProjectionState state, string property) => state.Name = String(ref reader, property))
            .Add("graph", (ref Utf8JsonReader reader, GraphProjectionState state, string property) => state.Graph = String(ref reader, property))
            .Add("nodes", (ref Utf8JsonReader reader, GraphProjectionState state, string property) => state.Nodes = Array(ref reader, GraphElementHandlers, property))
            .Add("edges", (ref Utf8JsonReader reader, GraphProjectionState state, string property) => state.Edges = Array(ref reader, GraphElementHandlers, property))
            .Add("declaringSlice", (ref Utf8JsonReader reader, GraphProjectionState state, string property) => state.DeclaringSlice = SemanticId.Parse(String(ref reader, property)));

        public string? Name { get; set; }

        public string? Graph { get; set; }

        public SemanticId? DeclaringSlice { get; set; }

        public ImmutableArray<SemanticGraphElementHandlers> Nodes { get; set; }

        public ImmutableArray<SemanticGraphElementHandlers> Edges { get; set; }
    }

    sealed class GraphElementHandlersState() : ReadState(0)
    {
        public static readonly FieldTable<GraphElementHandlersState> Fields = new FieldTable<GraphElementHandlersState>("graph element handlers")
            .Add("name", (ref Utf8JsonReader reader, GraphElementHandlersState state, string property) => state.Name = String(ref reader, property))
            .Add("handlers", (ref Utf8JsonReader reader, GraphElementHandlersState state, string property) => state.Handlers = Array(ref reader, GraphHandler, property));

        public string? Name { get; set; }

        public ImmutableArray<SemanticGraphHandler> Handlers { get; set; }
    }

    sealed class GraphHandlerState() : ReadState(0)
    {
        public static readonly FieldTable<GraphHandlerState> Fields = new FieldTable<GraphHandlerState>("graph handler")
            .Add("event", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Event = SemanticId.Parse(String(ref reader, property)))
            .Add("key", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Key = Nested(ref reader, ProjectionValue, property))
            .Add("source", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Source = Nested(ref reader, ProjectionValue, property))
            .Add("target", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Target = Nested(ref reader, ProjectionValue, property))
            .Add("identity", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Identity = Nested(ref reader, ProjectionValue, property))
            .Add("forEach", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.ForEach = SemanticId.Parse(String(ref reader, property)))
            .Add("removes", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Removes = OnlyTrue(ref reader, property, "graph handler"))
            .Add("detach", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Detach = OnlyTrue(ref reader, property, "graph handler"))
            .Add("mappings", (ref Utf8JsonReader reader, GraphHandlerState state, string property) => state.Mappings = Array(ref reader, GraphMapping, property));

        public SemanticId Event { get; set; }

        public SemanticProjectionValue? Key { get; set; }

        public SemanticProjectionValue? Source { get; set; }

        public SemanticProjectionValue? Target { get; set; }

        public SemanticProjectionValue? Identity { get; set; }

        public SemanticId? ForEach { get; set; }

        public bool Removes { get; set; }

        public bool Detach { get; set; }

        public ImmutableArray<SemanticGraphMapping> Mappings { get; set; }
    }

    sealed class GraphMappingState() : ReadState(0)
    {
        public static readonly FieldTable<GraphMappingState> Fields = new FieldTable<GraphMappingState>("graph mapping")
            .Add("name", (ref Utf8JsonReader reader, GraphMappingState state, string property) => state.Name = String(ref reader, property))
            .Add("operation", (ref Utf8JsonReader reader, GraphMappingState state, string property) => state.Operation = ParseProjectionOperation(String(ref reader, property)))
            .Add("source", (ref Utf8JsonReader reader, GraphMappingState state, string property) => state.Source = Nested(ref reader, ProjectionValue, property))
            .Add("factor", (ref Utf8JsonReader reader, GraphMappingState state, string property) => state.Factor = Nested(ref reader, ProjectionValue, property));

        public string? Name { get; set; }

        public SemanticProjectionOperation? Operation { get; set; }

        public SemanticProjectionValue? Source { get; set; }

        public SemanticProjectionValue? Factor { get; set; }
    }
}
#pragma warning restore IDE0350
