// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticStateEntry StateEntry(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "state entry");
        var state = new StateEntryReadState(schemaVersion);
        StateEntryReadState.Fields.Read(ref reader, state);

        var entryKind = ParseStateEntryKind(state.Kind, schemaVersion);
        Required(StateEntryMatchesKind(entryKind, state), "state entry");
        return new(entryKind!.Value, state.Command, state.Workflow) { System = state.System, Ability = state.Ability, Inputs = state.Inputs, RequirementId = state.Requirement };
    }

    static SemanticStateEntryKind? ParseStateEntryKind(string? kind, uint schemaVersion) => kind switch
    {
        "send" => SemanticStateEntryKind.SendCommand,
        "start" => SemanticStateEntryKind.StartWorkflow,
        "invoke" when schemaVersion >= 51 => SemanticStateEntryKind.InvokeAbility,
        "body" when schemaVersion >= 51 => SemanticStateEntryKind.RunBody,
        _ => null
    };

    static bool StateEntryMatchesKind(SemanticStateEntryKind? kind, StateEntryReadState state)
    {
        var hasCommandOrWorkflow = state.Command.IsSet || state.Workflow is not null;
        return kind switch
        {
            SemanticStateEntryKind.SendCommand => state.Command.IsSet && state.Workflow is null,
            SemanticStateEntryKind.StartWorkflow => !state.Command.IsSet && state.Workflow is not null,
            SemanticStateEntryKind.InvokeAbility => !hasCommandOrWorkflow && state.System.IsSet && state.Ability is not null,
            SemanticStateEntryKind.RunBody => !hasCommandOrWorkflow && !state.System.IsSet && state.Ability is null,
            _ => false
        };
    }

    sealed class StateEntryReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<StateEntryReadState> Fields = new FieldTable<StateEntryReadState>("state entry")
            .Add("kind", (ref Utf8JsonReader reader, StateEntryReadState state, string property) => state.Kind = String(ref reader, property))
            .Add("command", (ref Utf8JsonReader reader, StateEntryReadState state, string property) => state.Command = Identifier(ref reader, property))
            .Add("workflow", (ref Utf8JsonReader reader, StateEntryReadState state, string property) => state.Workflow = String(ref reader, property))
            .Add("system", 51, (ref Utf8JsonReader reader, StateEntryReadState state, string property) => state.System = Identifier(ref reader, property))
            .Add("ability", 51, (ref Utf8JsonReader reader, StateEntryReadState state, string property) => state.Ability = String(ref reader, property))
            .Add("inputs", 51, (ref Utf8JsonReader reader, StateEntryReadState state, string property) => state.Inputs = Array(ref reader, (ref Utf8JsonReader item) => AbilityInput(ref item, state.SchemaVersion), property))
            .Add("requirement", 51, (ref Utf8JsonReader reader, StateEntryReadState state, string property) => state.Requirement = String(ref reader, property));

        public string? Kind { get; set; }

        public SemanticId Command { get; set; }

        public string? Workflow { get; set; }

        public SemanticId System { get; set; }

        public string? Ability { get; set; }

        public ImmutableArray<SemanticAbilityInputMapping> Inputs { get; set; } = [];

        public string? Requirement { get; set; }
    }
}
#pragma warning restore IDE0350
