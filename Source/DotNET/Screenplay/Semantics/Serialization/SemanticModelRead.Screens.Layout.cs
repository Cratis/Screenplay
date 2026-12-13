// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticScreenLayout ScreenLayout(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen layout");
        var state = new ScreenLayoutReadState();
        ScreenLayoutReadState.PropertyReaders.Read(ref reader, state);

        Required(!state.Fits.IsDefault && !state.Regions.IsDefault, "screen layout");
        return new(state.Fits, state.Regions);
    }

    static SemanticScreenRegion ScreenRegion(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen region");
        var state = new ScreenRegionReadState();
        ScreenRegionReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Kind is not null && !state.Regions.IsDefault, "screen region");
        return new(state.Kind!, state.Regions) { Name = state.Name, Shows = state.Shows, Title = state.Title, Actions = state.Actions };
    }

    sealed class ScreenLayoutReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenLayoutReadState> PropertyReaders = new FieldTable<ScreenLayoutReadState>("screen layout")
            .Add("fits", (ref Utf8JsonReader reader, ScreenLayoutReadState state, string property) => state.Fits = StringArray(ref reader, property))
            .Add("regions", (ref Utf8JsonReader reader, ScreenLayoutReadState state, string property) => state.Regions = Array(ref reader, ScreenRegion, property));

        public ImmutableArray<string> Fits { get; set; }

        public ImmutableArray<SemanticScreenRegion> Regions { get; set; }
    }

    sealed class ScreenRegionReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenRegionReadState> PropertyReaders = new FieldTable<ScreenRegionReadState>("screen region")
            .Add("kind", (ref Utf8JsonReader reader, ScreenRegionReadState state, string property) => state.Kind = String(ref reader, property))
            .Add("name", (ref Utf8JsonReader reader, ScreenRegionReadState state, string property) => state.Name = String(ref reader, property))
            .Add("shows", (ref Utf8JsonReader reader, ScreenRegionReadState state, string property) => state.Shows = String(ref reader, property))
            .Add("title", (ref Utf8JsonReader reader, ScreenRegionReadState state, string property) => state.Title = String(ref reader, property))
            .Add("actions", (ref Utf8JsonReader reader, ScreenRegionReadState state, string property) => state.Actions = StringArray(ref reader, property))
            .Add("regions", (ref Utf8JsonReader reader, ScreenRegionReadState state, string property) => state.Regions = Array(ref reader, ScreenRegion, property));

        public string? Kind { get; set; }

        public string? Name { get; set; }

        public string? Shows { get; set; }

        public string? Title { get; set; }

        public ImmutableArray<string> Actions { get; set; } = [];

        public ImmutableArray<SemanticScreenRegion> Regions { get; set; }
    }
}
#pragma warning restore IDE0350
