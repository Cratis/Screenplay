// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    internal static SemanticScreen Screen(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "screen");
        var state = new ScreenReadState(schemaVersion);
        ScreenReadState.PropertyReaders.Read(ref reader, state);

        Required(state.HasIdentity && state.Title is not null && !state.Data.IsDefault && !state.Actions.IsDefault && !state.Navigation.IsDefault && state.Layout is not null, "screen");
        return new(state.Id, state.Name!, state.Title!, state.Data, state.Actions, state.Navigation, state.Layout!) { TitleFrom = state.TitleFrom, Description = state.Description, Extensions = state.Extensions, Components = state.Components, Available = state.Available, Needs = state.Needs, Scope = state.Scope };
    }

    static SemanticScreenTitleBinding ScreenTitleBinding(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen title binding");
        var state = new ScreenTitleBindingReadState();
        ScreenTitleBindingReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Data.IsSet && state.Path is not null, "screen title binding");
        return new(state.Data, state.Path!);
    }

    sealed class ScreenReadState(uint schemaVersion) : IdentifiedReadState(schemaVersion)
    {
        public static readonly FieldTable<ScreenReadState> PropertyReaders = TableFor<ScreenReadState>("screen")
            .Add("title", (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Title = String(ref reader, property))
            .Add("titleFrom", SemanticVersion.V65.Major, (ref Utf8JsonReader reader, ScreenReadState state, string property) =>
            {
                RequiredRead(ref reader, property);
                state.TitleFrom = ScreenTitleBinding(ref reader);
            })
            .Add("description", (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Description = String(ref reader, property))
            .Add("data", (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Data = Array(ref reader, (ref Utf8JsonReader item) => ScreenData(ref item, state.SchemaVersion), property))
            .Add("actions", (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Actions = Array(ref reader, ScreenAction, property))
            .Add("navigation", (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Navigation = Array(ref reader, (ref Utf8JsonReader item) => ScreenNavigation(ref item, state.SchemaVersion), property))
            .Add("layout", (ref Utf8JsonReader reader, ScreenReadState state, string property) =>
            {
                RequiredRead(ref reader, property);
                state.Layout = ScreenLayout(ref reader);
            })
            .Add("extensions", 52, (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Extensions = Array(ref reader, ScreenExtension, property))
            .Add("available", 53, (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Available = Array(ref reader, AvailabilityRequirement, property))
            .Add("components", 52, (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Components = Array(ref reader, ScreenComponent, property))
            .Add("needs", 56, (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Needs = Array(ref reader, ScreenNeed, property))
            .Add("scope", 56, (ref Utf8JsonReader reader, ScreenReadState state, string property) => state.Scope = String(ref reader, property));

        public string? Title { get; set; }

        public SemanticScreenTitleBinding? TitleFrom { get; set; }

        public string? Description { get; set; }

        public ImmutableArray<SemanticScreenData> Data { get; set; }

        public ImmutableArray<SemanticScreenAction> Actions { get; set; }

        public ImmutableArray<SemanticScreenNavigation> Navigation { get; set; }

        public SemanticScreenLayout? Layout { get; set; }

        public ImmutableArray<SemanticScreenExtension> Extensions { get; set; } = [];

        public ImmutableArray<SemanticScreenComponent> Components { get; set; } = [];

        public ImmutableArray<SemanticAvailabilityRequirement> Available { get; set; } = [];

        public ImmutableArray<SemanticScreenNeed> Needs { get; set; } = [];

        public string? Scope { get; set; }
    }

    sealed class ScreenTitleBindingReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenTitleBindingReadState> PropertyReaders = new FieldTable<ScreenTitleBindingReadState>("screen title binding")
            .Add("data", (ref Utf8JsonReader reader, ScreenTitleBindingReadState state, string property) => state.Data = Identifier(ref reader, property))
            .Add("property", (ref Utf8JsonReader reader, ScreenTitleBindingReadState state, string property) => state.Path = String(ref reader, property));

        public SemanticId Data { get; set; }

        public string? Path { get; set; }
    }
}
#pragma warning restore IDE0350
