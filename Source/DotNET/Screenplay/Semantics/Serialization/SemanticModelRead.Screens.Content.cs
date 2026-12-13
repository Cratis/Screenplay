// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticScreenExtension ScreenExtension(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen extension");
        var state = new ScreenExtensionReadState();
        ScreenExtensionReadState.PropertyReaders.Read(ref reader, state);

        Required(state.System.IsSet && state.ExtensionReference is not null, "screen extension");
        return new(state.System, state.ExtensionReference!);
    }

    static SemanticScreenComponent ScreenComponent(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen component");
        var state = new ScreenComponentReadState();
        ScreenComponentReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Name is not null && state.System.IsSet && state.Component is not null && !state.Properties.IsDefault && !state.Handles.IsDefault, "screen component");
        return new(state.Name!, state.System, state.Component!, state.Properties, state.Handles);
    }

    static SemanticScreenSignalHandler ScreenSignalHandler(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen signal handler");
        var state = new ScreenSignalHandlerReadState();
        ScreenSignalHandlerReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Signal is not null && !state.Commands.IsDefault, "screen signal handler");
        return new(state.Signal!, state.Commands);
    }

    static SemanticScreenData ScreenData(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "screen data");
        var state = new ScreenDataReadState(schemaVersion);
        ScreenDataReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Query.IsSet && !state.Fields.IsDefault, "screen data");
        return new(state.Query, state.Fields) { By = state.By, Filters = state.Filters, Available = state.Available };
    }

    static SemanticScreenField ScreenField(ref Utf8JsonReader reader)
    {
        Object(ref reader, "screen field");
        var state = new ScreenFieldReadState();
        ScreenFieldReadState.PropertyReaders.Read(ref reader, state);

        Required(state.Name is not null, "screen field");
        return new(state.Name!, state.Label);
    }

    sealed class ScreenExtensionReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenExtensionReadState> PropertyReaders = new FieldTable<ScreenExtensionReadState>("screen extension")
            .Add("system", (ref Utf8JsonReader reader, ScreenExtensionReadState state, string property) => state.System = Identifier(ref reader, property))
            .Add("reference", (ref Utf8JsonReader reader, ScreenExtensionReadState state, string property) => state.ExtensionReference = String(ref reader, property));

        public SemanticId System { get; set; }

        public string? ExtensionReference { get; set; }
    }

    sealed class ScreenComponentReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenComponentReadState> PropertyReaders = new FieldTable<ScreenComponentReadState>("screen component")
            .Add("name", (ref Utf8JsonReader reader, ScreenComponentReadState state, string property) => state.Name = String(ref reader, property))
            .Add("system", (ref Utf8JsonReader reader, ScreenComponentReadState state, string property) => state.System = Identifier(ref reader, property))
            .Add("component", (ref Utf8JsonReader reader, ScreenComponentReadState state, string property) => state.Component = String(ref reader, property))
            .Add("properties", (ref Utf8JsonReader reader, ScreenComponentReadState state, string property) => state.Properties = StringArray(ref reader, property))
            .Add("handles", (ref Utf8JsonReader reader, ScreenComponentReadState state, string property) => state.Handles = Array(ref reader, ScreenSignalHandler, property));

        public string? Name { get; set; }

        public SemanticId System { get; set; }

        public string? Component { get; set; }

        public ImmutableArray<string> Properties { get; set; }

        public ImmutableArray<SemanticScreenSignalHandler> Handles { get; set; }
    }

    sealed class ScreenSignalHandlerReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenSignalHandlerReadState> PropertyReaders = new FieldTable<ScreenSignalHandlerReadState>("screen signal handler")
            .Add("signal", (ref Utf8JsonReader reader, ScreenSignalHandlerReadState state, string property) => state.Signal = String(ref reader, property))
            .Add("commands", (ref Utf8JsonReader reader, ScreenSignalHandlerReadState state, string property) => state.Commands = [.. StringArray(ref reader, property).Select(SemanticId.Parse)]);

        public string? Signal { get; set; }

        public ImmutableArray<SemanticId> Commands { get; set; }
    }

    sealed class ScreenDataReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<ScreenDataReadState> PropertyReaders = new FieldTable<ScreenDataReadState>("screen data")
            .Add("query", (ref Utf8JsonReader reader, ScreenDataReadState state, string property) => state.Query = Identifier(ref reader, property))
            .Add("by", (ref Utf8JsonReader reader, ScreenDataReadState state, string property) => state.By = String(ref reader, property))
            .Add("fields", (ref Utf8JsonReader reader, ScreenDataReadState state, string property) => state.Fields = Array(ref reader, ScreenField, property))
            .Add("filters", SemanticVersion.V66.Major, (ref Utf8JsonReader reader, ScreenDataReadState state, string property) => state.Filters = Array(ref reader, QueryFilterValue, property))
            .Add("available", (ref Utf8JsonReader reader, ScreenDataReadState state, string property) => state.Available = Array(ref reader, AvailabilityRequirement, property));

        public SemanticId Query { get; set; }

        public string? By { get; set; }

        public ImmutableArray<SemanticScreenField> Fields { get; set; }

        public ImmutableArray<SemanticQueryFilterValue> Filters { get; set; } = [];

        public ImmutableArray<SemanticAvailabilityRequirement> Available { get; set; } = [];
    }

    sealed class ScreenFieldReadState() : ReadState(0)
    {
        public static readonly FieldTable<ScreenFieldReadState> PropertyReaders = new FieldTable<ScreenFieldReadState>("screen field")
            .Add("path", (ref Utf8JsonReader reader, ScreenFieldReadState state, string property) => state.Name = String(ref reader, property))
            .Add("label", (ref Utf8JsonReader reader, ScreenFieldReadState state, string property) => state.Label = String(ref reader, property));

        public string? Name { get; set; }

        public string? Label { get; set; }
    }
}
#pragma warning restore IDE0350
