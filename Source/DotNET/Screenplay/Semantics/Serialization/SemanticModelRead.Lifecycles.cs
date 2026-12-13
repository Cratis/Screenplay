// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    internal static SemanticStateMachine StateMachine(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "state machine");
        var state = new StateMachineReadState(schemaVersion);
        StateMachineReadState.Fields.Read(ref reader, state);

        Required(state.Name is not null && state.ReadModel.IsSet && !state.States.IsDefault && !state.Transitions.IsDefault, "state machine");
        return new(state.Name!, state.ReadModel, state.States, state.Transitions) { Specifications = state.Specifications };
    }

    static SemanticState State(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "state");
        var state = new StateReadState(schemaVersion);
        StateReadState.Fields.Read(ref reader, state);

        Required(state.Name is not null && state.Initial is not null && state.Final is not null && !state.Entering.IsDefault, "state");
        return new(state.Name!, state.Initial!.Value, state.Final!.Value, state.Entering);
    }

    static SemanticStateTransition StateTransition(ref Utf8JsonReader reader)
    {
        Object(ref reader, "state transition");
        var state = new StateTransitionReadState();
        StateTransitionReadState.Fields.Read(ref reader, state);

        Required(state.From is not null && state.Event.IsSet && state.To is not null, "state transition");
        return new(state.From!, state.Event, state.Guard, state.To!);
    }

    sealed class StateMachineReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<StateMachineReadState> Fields = new FieldTable<StateMachineReadState>("state machine")
            .Add("name", (ref Utf8JsonReader reader, StateMachineReadState state, string property) => state.Name = String(ref reader, property))
            .Add("readModel", (ref Utf8JsonReader reader, StateMachineReadState state, string property) => state.ReadModel = Identifier(ref reader, property))
            .Add("states", (ref Utf8JsonReader reader, StateMachineReadState state, string property) => state.States = Array(ref reader, (ref Utf8JsonReader item) => State(ref item, state.SchemaVersion), property))
            .Add("transitions", (ref Utf8JsonReader reader, StateMachineReadState state, string property) => state.Transitions = Array(ref reader, StateTransition, property))
            .Add("specifications", (ref Utf8JsonReader reader, StateMachineReadState state, string property) => state.Specifications = Array(ref reader, (ref Utf8JsonReader item) => LifecycleSpecification(ref item, state.SchemaVersion), property));

        public string? Name { get; set; }

        public SemanticId ReadModel { get; set; }

        public ImmutableArray<SemanticState> States { get; set; }

        public ImmutableArray<SemanticStateTransition> Transitions { get; set; }

        public ImmutableArray<SemanticLifecycleSpecification> Specifications { get; set; } = ImmutableArray<SemanticLifecycleSpecification>.Empty;
    }

    sealed class StateReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<StateReadState> Fields = new FieldTable<StateReadState>("state")
            .Add("name", (ref Utf8JsonReader reader, StateReadState state, string property) => state.Name = String(ref reader, property))
            .Add("initial", (ref Utf8JsonReader reader, StateReadState state, string property) => state.Initial = Boolean(ref reader, property))
            .Add("final", (ref Utf8JsonReader reader, StateReadState state, string property) => state.Final = Boolean(ref reader, property))
            .Add("entering", (ref Utf8JsonReader reader, StateReadState state, string property) => state.Entering = Array(ref reader, (ref Utf8JsonReader item) => StateEntry(ref item, state.SchemaVersion), property));

        public string? Name { get; set; }

        public bool? Initial { get; set; }

        public bool? Final { get; set; }

        public ImmutableArray<SemanticStateEntry> Entering { get; set; }
    }

    sealed class StateTransitionReadState() : ReadState(0)
    {
        public static readonly FieldTable<StateTransitionReadState> Fields = new FieldTable<StateTransitionReadState>("state transition")
            .Add("from", (ref Utf8JsonReader reader, StateTransitionReadState state, string property) => state.From = String(ref reader, property))
            .Add("event", (ref Utf8JsonReader reader, StateTransitionReadState state, string property) => state.Event = Identifier(ref reader, property))
            .Add("guard", (ref Utf8JsonReader reader, StateTransitionReadState state, string property) => state.Guard = Nested(ref reader, Condition, property))
            .Add("to", (ref Utf8JsonReader reader, StateTransitionReadState state, string property) => state.To = String(ref reader, property));

        public string? From { get; set; }

        public SemanticId Event { get; set; }

        public SemanticCondition? Guard { get; set; }

        public string? To { get; set; }
    }
}
#pragma warning restore IDE0350
