// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    internal static SemanticGraph Graph(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph");
        var state = new GraphState();
        GraphState.Fields.Read(ref reader, state);
        Required(state.Name is not null && !state.Nodes.IsDefault && !state.Edges.IsDefault, "graph");
        return new(state.Name!, state.Nodes, state.Edges);
    }

    static SemanticGraphNode GraphNode(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph node");
        var state = new GraphNodeState();
        GraphNodeState.Fields.Read(ref reader, state);
        Required(state.Label is not null && !state.Properties.IsDefault, "graph node");
        return new(state.Label!, state.Properties);
    }

    static SemanticGraphEdge GraphEdge(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph edge");
        var state = new GraphEdgeState();
        GraphEdgeState.Fields.Read(ref reader, state);
        Required(state.Type is not null && state.Source is not null && state.Target is not null && !state.Properties.IsDefault, "graph edge");
        return new(state.Type!, state.Source!, state.Target!, state.Properties) { IdentifiedBy = state.IdentifiedBy };
    }

    static SemanticGraphProperty GraphProperty(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph property");
        var state = new GraphPropertyState();
        GraphPropertyState.Fields.Read(ref reader, state);
        Required(state.Name is not null && state.Type is not null && state.Key is not null, "graph property");
        return new(state.Name!, state.Type!, state.Key!.Value);
    }

    sealed class GraphState() : ReadState(0)
    {
        public static readonly FieldTable<GraphState> Fields = new FieldTable<GraphState>("graph")
            .Add("name", (ref Utf8JsonReader reader, GraphState state, string property) => state.Name = String(ref reader, property))
            .Add("nodes", (ref Utf8JsonReader reader, GraphState state, string property) => state.Nodes = Array(ref reader, GraphNode, property))
            .Add("edges", (ref Utf8JsonReader reader, GraphState state, string property) => state.Edges = Array(ref reader, GraphEdge, property));

        public string? Name { get; set; }

        public ImmutableArray<SemanticGraphNode> Nodes { get; set; }

        public ImmutableArray<SemanticGraphEdge> Edges { get; set; }
    }

    sealed class GraphNodeState() : ReadState(0)
    {
        public static readonly FieldTable<GraphNodeState> Fields = new FieldTable<GraphNodeState>("graph node")
            .Add("label", (ref Utf8JsonReader reader, GraphNodeState state, string property) => state.Label = String(ref reader, property))
            .Add("properties", (ref Utf8JsonReader reader, GraphNodeState state, string property) => state.Properties = Array(ref reader, GraphProperty, property));

        public string? Label { get; set; }

        public ImmutableArray<SemanticGraphProperty> Properties { get; set; }
    }

    sealed class GraphEdgeState() : ReadState(0)
    {
        public static readonly FieldTable<GraphEdgeState> Fields = new FieldTable<GraphEdgeState>("graph edge")
            .Add("type", (ref Utf8JsonReader reader, GraphEdgeState state, string property) => state.Type = String(ref reader, property))
            .Add("sourceLabel", (ref Utf8JsonReader reader, GraphEdgeState state, string property) => state.Source = String(ref reader, property))
            .Add("targetLabel", (ref Utf8JsonReader reader, GraphEdgeState state, string property) => state.Target = String(ref reader, property))
            .Add("identityProperty", (ref Utf8JsonReader reader, GraphEdgeState state, string property) => state.IdentifiedBy = String(ref reader, property))
            .Add("properties", (ref Utf8JsonReader reader, GraphEdgeState state, string property) => state.Properties = Array(ref reader, GraphProperty, property));

        public string? Type { get; set; }

        public string? Source { get; set; }

        public string? Target { get; set; }

        public string? IdentifiedBy { get; set; }

        public ImmutableArray<SemanticGraphProperty> Properties { get; set; }
    }

    sealed class GraphPropertyState() : ReadState(0)
    {
        public static readonly FieldTable<GraphPropertyState> Fields = new FieldTable<GraphPropertyState>("graph property")
            .Add("name", (ref Utf8JsonReader reader, GraphPropertyState state, string property) => state.Name = String(ref reader, property))
            .Add("type", (ref Utf8JsonReader reader, GraphPropertyState state, string property) => state.Type = Nested(ref reader, TypeReference, property))
            .Add("key", (ref Utf8JsonReader reader, GraphPropertyState state, string property) => state.Key = Boolean(ref reader, property));

        public string? Name { get; set; }

        public SemanticTypeReference? Type { get; set; }

        public bool? Key { get; set; }
    }
}
#pragma warning restore IDE0350
