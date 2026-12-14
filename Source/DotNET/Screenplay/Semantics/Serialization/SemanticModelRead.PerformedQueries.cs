// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
/// <summary>
/// Reads the queries a performer answers (ESM v79).
/// </summary>
internal static partial class SemanticModelRead
{
    internal static SemanticPerformedQuery PerformedQuery(ref Utf8JsonReader reader)
    {
        Object(ref reader, "performed query");
        var state = new PerformedQueryState();
        PerformedQueryState.Fields.Read(ref reader, state);
        Required(state.HasIdentity && state.ReadModel is not null && state.Cardinality is not null && state.Delivery is not null && !state.Arguments.IsDefault, "performed query");
        return new(state.Id, state.Name!, state.ReadModel!.Value, state.Cardinality!.Value, state.Delivery!.Value, state.Arguments) { Authorization = state.Authorization };
    }

    static SemanticPerformedQueryArgument PerformedQueryArgument(ref Utf8JsonReader reader)
    {
        Object(ref reader, "performed query argument");
        var seen = NewSeen();
        string? name = null;
        SemanticPerformedQueryArgumentKind? kind = null;
        SemanticTypeReference? type = null;
        bool? optional = null;
        while (NextProperty(ref reader, seen, "performed query argument") is { } property)
        {
            switch (property)
            {
                case "name": name = String(ref reader, property); break;
                case "kind": kind = ParsePerformedQueryArgumentKind(String(ref reader, property)); break;
                case "type": type = Nested(ref reader, TypeReference, property); break;
                case "optional": optional = Boolean(ref reader, property); break;
                default: throw Unknown(property, "performed query argument");
            }
        }

        Required(name is not null && kind is not null && type is not null && optional is not null, "performed query argument");
        return new(name!, kind!.Value, type, optional!.Value);
    }

    static SemanticPerformedQueryArgumentKind ParsePerformedQueryArgumentKind(string value) => value switch
    {
        "key" => SemanticPerformedQueryArgumentKind.Key,
        "filter" => SemanticPerformedQueryArgumentKind.Filter,
        _ => throw new InvalidSemanticContract($"Unknown performed query argument kind '{value}'.")
    };

    sealed class PerformedQueryState() : IdentifiedReadState(0)
    {
        public static readonly FieldTable<PerformedQueryState> Fields = TableFor<PerformedQueryState>("performed query")
            .Add("readModel", (ref Utf8JsonReader reader, PerformedQueryState state, string property) => state.ReadModel = Identifier(ref reader, property))
            .Add("cardinality", (ref Utf8JsonReader reader, PerformedQueryState state, string property) => state.Cardinality = ParseQueryCardinality(String(ref reader, property)))
            .Add("delivery", (ref Utf8JsonReader reader, PerformedQueryState state, string property) => state.Delivery = ParseQueryDelivery(String(ref reader, property)))
            .Add("arguments", (ref Utf8JsonReader reader, PerformedQueryState state, string property) => state.Arguments = Array(ref reader, PerformedQueryArgument, property))
            .Add("authorization", (ref Utf8JsonReader reader, PerformedQueryState state, string property) => state.Authorization = Nested(ref reader, SemanticModelRead.Authorization, property));

        public SemanticId? ReadModel { get; set; }

        public SemanticQueryCardinality? Cardinality { get; set; }

        public SemanticQueryDelivery? Delivery { get; set; }

        public ImmutableArray<SemanticPerformedQueryArgument> Arguments { get; set; }

        public SemanticAuthorization? Authorization { get; set; }
    }
}
