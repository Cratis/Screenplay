// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticScreenAction ScreenAction(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen action");
        var state = new ScreenActionReadState();
        ScreenActionReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Command.IsSet && state.Label is not null && state.Subject is not null && !state.Inputs.IsDefault, "screen action");
        return new(state.Command, state.Label!, state.Subject!, state.Inputs) { When = state.When, Then = state.Then, Available = state.Available };
    }

    static SemanticScreenInput ScreenInput(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen input");
        var state = new ScreenInputReadState();
        ScreenInputReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Target.IsSet, "screen input");
        return new(state.Target, state.From);
    }

    static SemanticScreenNavigation ScreenNavigation(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "screen navigation");
        var state = new ScreenNavigationReadState(schemaVersion);
        ScreenNavigationReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Screen.IsSet && state.Trigger is not null, "screen navigation");
        return new(state.Screen, state.Trigger!) { By = state.By, Opens = state.Opens, Parameters = state.Parameters };
    }

    static SemanticScreenNavigationParameter ScreenNavigationParameter(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen dialog parameter");
        var state = new ScreenNavigationParameterReadState();
        ScreenNavigationParameterReadState.PropertyReaders.Read(ref reader, state);
        Required(state.Name is not null && state.Argument.IsSet && state.From is not null, "screen dialog parameter");
        return new(state.Name!, state.Argument, state.From!);
    }

    sealed class ScreenActionReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenActionReadState> PropertyReaders = new FieldTable<ScreenActionReadState>("screen action")
            .Add("command", (ref Utf8JsonReader reader, ScreenActionReadState state, string property) => state.Command = Identifier(ref reader, property))
            .Add("label", (ref Utf8JsonReader reader, ScreenActionReadState state, string property) => state.Label = String(ref reader, property))
            .Add("subject", (ref Utf8JsonReader reader, ScreenActionReadState state, string property) => state.Subject = String(ref reader, property))
            .Add("inputs", (ref Utf8JsonReader reader, ScreenActionReadState state, string property) => state.Inputs = Array(ref reader, ScreenInput, property))
            .Add("when", (ref Utf8JsonReader reader, ScreenActionReadState state, string property) => state.When = String(ref reader, property))
            .Add("then", (ref Utf8JsonReader reader, ScreenActionReadState state, string property) => state.Then = Identifier(ref reader, property))
            .Add("available", (ref Utf8JsonReader reader, ScreenActionReadState state, string property) => state.Available = Array(ref reader, AvailabilityRequirement, property));

        public SemanticId Command { get; set; }

        public string? Label { get; set; }

        public string? Subject { get; set; }

        public string? When { get; set; }

        public SemanticId? Then { get; set; }

        public ImmutableArray<SemanticScreenInput> Inputs { get; set; }

        public ImmutableArray<SemanticAvailabilityRequirement> Available { get; set; } = [];
    }

    sealed class ScreenInputReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenInputReadState> PropertyReaders = new FieldTable<ScreenInputReadState>("screen input")
            .Add("property", (ref Utf8JsonReader reader, ScreenInputReadState state, string property) => state.Target = Identifier(ref reader, property))
            .Add("from", (ref Utf8JsonReader reader, ScreenInputReadState state, string property) => state.From = String(ref reader, property));

        public SemanticId Target { get; set; }

        public string? From { get; set; }
    }

    sealed class ScreenNavigationReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<ScreenNavigationReadState> PropertyReaders = new FieldTable<ScreenNavigationReadState>("screen navigation")
            .Add("screen", (ref Utf8JsonReader reader, ScreenNavigationReadState state, string property) => state.Screen = Identifier(ref reader, property))
            .Add("trigger", (ref Utf8JsonReader reader, ScreenNavigationReadState state, string property) => state.Trigger = String(ref reader, property))
            .Add("by", (ref Utf8JsonReader reader, ScreenNavigationReadState state, string property) => state.By = String(ref reader, property))
            .Add("opens", (ref Utf8JsonReader reader, ScreenNavigationReadState state, string property) => state.Opens = String(ref reader, property))
            .Add("parameters", SemanticVersion.V84.Major, (ref Utf8JsonReader reader, ScreenNavigationReadState state, string property) => state.Parameters = Array(ref reader, ScreenNavigationParameter, property));

        public SemanticId Screen { get; set; }

        public string? Trigger { get; set; }

        public string? By { get; set; }

        public string? Opens { get; set; }

        public ImmutableArray<SemanticScreenNavigationParameter> Parameters { get; set; } = [];
    }

    sealed class ScreenNavigationParameterReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenNavigationParameterReadState> PropertyReaders = new FieldTable<ScreenNavigationParameterReadState>("screen dialog parameter")
            .Add("name", (ref Utf8JsonReader reader, ScreenNavigationParameterReadState state, string property) => state.Name = String(ref reader, property))
            .Add("argument", (ref Utf8JsonReader reader, ScreenNavigationParameterReadState state, string property) => state.Argument = Identifier(ref reader, property))
            .Add("from", (ref Utf8JsonReader reader, ScreenNavigationParameterReadState state, string property) => state.From = String(ref reader, property));

        public string? Name { get; set; }

        public SemanticId Argument { get; set; }

        public string? From { get; set; }
    }
}
#pragma warning restore IDE0350
