// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticGraphCollect GraphCollect(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph collect");
        var state = new GraphCollectState();
        GraphCollectState.Fields.Read(ref reader, state);
        Required(state.Target is not null && state.From is not null && state.Hop is not null && state.Cardinality is not null && state.Row is not null && !state.Members.IsDefault, "graph collect");
        return new(state.Target!.Value, state.From!, state.Hop!, state.Cardinality!.Value, state.Row!.Value, state.Members);
    }

    static SemanticGraphCollectMember GraphCollectMember(ref Utf8JsonReader reader)
    {
        Object(ref reader, "graph collect member");
        var state = new GraphCollectMemberState();
        GraphCollectMemberState.Fields.Read(ref reader, state);
        Required(state.Target is not null && state.Kind is not null && state.Source is not null, "graph collect member");
        return new(state.Target!.Value, state.Kind!.Value, state.Source!);
    }

    static SemanticGraphCollectCardinality ReadGraphCollectCardinality(ref Utf8JsonReader reader, string property) => String(ref reader, property) switch
    {
        "many" => SemanticGraphCollectCardinality.Many,
        "one" => SemanticGraphCollectCardinality.One,
        var other => throw new InvalidSemanticContract($"Unknown graph collect cardinality '{other}'.")
    };

    static SemanticGraphCollectMemberKind ReadGraphCollectMemberKind(ref Utf8JsonReader reader, string property) => String(ref reader, property) switch
    {
        "property" => SemanticGraphCollectMemberKind.Property,
        "edgeProperty" => SemanticGraphCollectMemberKind.EdgeProperty,
        var other => throw new InvalidSemanticContract($"Unknown graph collect member kind '{other}'.")
    };

    sealed class GraphCollectState() : ReadState(0)
    {
        public static readonly FieldTable<GraphCollectState> Fields = new FieldTable<GraphCollectState>("graph collect")
            .Add("property", (ref Utf8JsonReader reader, GraphCollectState state, string property) => state.Target = Identifier(ref reader, property))
            .Add("from", (ref Utf8JsonReader reader, GraphCollectState state, string property) => state.From = String(ref reader, property))
            .Add("hop", (ref Utf8JsonReader reader, GraphCollectState state, string property) => state.Hop = Nested(ref reader, GraphHop, property))
            .Add("cardinality", (ref Utf8JsonReader reader, GraphCollectState state, string property) => state.Cardinality = ReadGraphCollectCardinality(ref reader, property))
            .Add("row", (ref Utf8JsonReader reader, GraphCollectState state, string property) => state.Row = Identifier(ref reader, property))
            .Add("members", (ref Utf8JsonReader reader, GraphCollectState state, string property) => state.Members = Array(ref reader, GraphCollectMember, property));

        public SemanticId? Target { get; set; }

        public string? From { get; set; }

        public SemanticGraphHop? Hop { get; set; }

        public SemanticGraphCollectCardinality? Cardinality { get; set; }

        public SemanticId? Row { get; set; }

        public ImmutableArray<SemanticGraphCollectMember> Members { get; set; }
    }

    sealed class GraphCollectMemberState() : ReadState(0)
    {
        public static readonly FieldTable<GraphCollectMemberState> Fields = new FieldTable<GraphCollectMemberState>("graph collect member")
            .Add("property", (ref Utf8JsonReader reader, GraphCollectMemberState state, string property) => state.Target = Identifier(ref reader, property))
            .Add("kind", (ref Utf8JsonReader reader, GraphCollectMemberState state, string property) => state.Kind = ReadGraphCollectMemberKind(ref reader, property))
            .Add("source", (ref Utf8JsonReader reader, GraphCollectMemberState state, string property) => state.Source = String(ref reader, property));

        public SemanticId? Target { get; set; }

        public SemanticGraphCollectMemberKind? Kind { get; set; }

        public string? Source { get; set; }
    }
}
#pragma warning restore IDE0350
