// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticScreenNeed ScreenNeed(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen need");
        var state = new ScreenNeedReadState();
        ScreenNeedReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Name is not null && state.Shape is not null && state.Many is not null && !state.Fields.IsDefault, "screen need");
        return new(state.Name!, state.Shape!, state.Many!.Value, state.Fields);
    }

    static SemanticScreenAdoption ScreenAdoption(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen adoption");
        var state = new ScreenAdoptionReadState();
        ScreenAdoptionReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Screen.IsSet && !state.Provisions.IsDefault, "screen adoption");
        return new(state.Screen, state.Provisions);
    }

    static SemanticScreenProvision ScreenProvision(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen provision");
        var state = new ScreenProvisionReadState();
        ScreenProvisionReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Need is not null && state.Query.IsSet && !state.Fields.IsDefault, "screen provision");
        return new(state.Need!, state.Query, state.Fields) { By = state.By };
    }

    static SemanticScreenProvisionField ScreenProvisionField(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen provision field");
        var state = new ScreenProvisionFieldReadState();
        ScreenProvisionFieldReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Field is not null && state.Path is not null, "screen provision field");
        return new(state.Field!, state.Path!);
    }

    sealed class ScreenNeedReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenNeedReadState> PropertyReaders = new FieldTable<ScreenNeedReadState>("screen need")
            .Add("name", (ref Utf8JsonReader reader, ScreenNeedReadState state, string property) => state.Name = String(ref reader, property))
            .Add("shape", (ref Utf8JsonReader reader, ScreenNeedReadState state, string property) => state.Shape = String(ref reader, property))
            .Add("many", (ref Utf8JsonReader reader, ScreenNeedReadState state, string property) => state.Many = Boolean(ref reader, property))
            .Add("fields", (ref Utf8JsonReader reader, ScreenNeedReadState state, string property) => state.Fields = Array(ref reader, ScreenField, property));

        public string? Name { get; set; }

        public string? Shape { get; set; }

        public bool? Many { get; set; }

        public ImmutableArray<SemanticScreenField> Fields { get; set; }
    }

    sealed class ScreenAdoptionReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenAdoptionReadState> PropertyReaders = new FieldTable<ScreenAdoptionReadState>("screen adoption")
            .Add("screen", (ref Utf8JsonReader reader, ScreenAdoptionReadState state, string property) => state.Screen = Identifier(ref reader, property))
            .Add("provisions", (ref Utf8JsonReader reader, ScreenAdoptionReadState state, string property) => state.Provisions = Array(ref reader, ScreenProvision, property));

        public SemanticId Screen { get; set; }

        public ImmutableArray<SemanticScreenProvision> Provisions { get; set; }
    }

    sealed class ScreenProvisionReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenProvisionReadState> PropertyReaders = new FieldTable<ScreenProvisionReadState>("screen provision")
            .Add("need", (ref Utf8JsonReader reader, ScreenProvisionReadState state, string property) => state.Need = String(ref reader, property))
            .Add("query", (ref Utf8JsonReader reader, ScreenProvisionReadState state, string property) => state.Query = Identifier(ref reader, property))
            .Add("by", (ref Utf8JsonReader reader, ScreenProvisionReadState state, string property) => state.By = String(ref reader, property))
            .Add("fields", (ref Utf8JsonReader reader, ScreenProvisionReadState state, string property) => state.Fields = Array(ref reader, ScreenProvisionField, property));

        public string? Need { get; set; }

        public SemanticId Query { get; set; }

        public string? By { get; set; }

        public ImmutableArray<SemanticScreenProvisionField> Fields { get; set; }
    }

    sealed class ScreenProvisionFieldReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenProvisionFieldReadState> PropertyReaders = new FieldTable<ScreenProvisionFieldReadState>("screen provision field")
            .Add("field", (ref Utf8JsonReader reader, ScreenProvisionFieldReadState state, string property) => state.Field = String(ref reader, property))
            .Add("path", (ref Utf8JsonReader reader, ScreenProvisionFieldReadState state, string property) => state.Path = String(ref reader, property));

        public string? Field { get; set; }

        public string? Path { get; set; }
    }
}
#pragma warning restore IDE0350
