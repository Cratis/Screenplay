// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    static SemanticWorkflowNode WorkflowNode(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "workflow node");
        var state = new WorkflowNodeReadState(schemaVersion);
        WorkflowNodeReadState.Fields.Read(ref reader, state);

        Required(state.Name is not null && state.Kind is not null, "workflow node");
        return new(state.Name!, state.Kind!.Value)
        {
            Id = state.Id,
            TriggerKind = state.Trigger,
            Event = state.Event,
            StateMachine = state.StateMachine,
            State = state.State,
            Every = state.Every,
            At = state.At,
            OnDayOfWeek = state.OnDayOfWeek,
            OnDayOfMonth = state.OnDayOfMonth,
            Command = state.Command,
            MaxAttempts = state.MaxAttempts,
            AttemptTimeout = state.AttemptTimeout,
            RetryDelay = state.RetryDelay,
            Condition = state.Condition,
            WhenTrue = state.WhenTrue,
            WhenFalse = state.WhenFalse,
            Duration = state.Duration,
            ExpiresAfter = state.ExpiresAfter,
            ApproverKind = state.ApproverKind,
            Approver = state.Approver,
            Items = state.Items,
            MaxParallel = state.MaxParallel,
            JoinMode = state.JoinMode,
            JoinCount = state.JoinCount,
            System = state.System,
            Ability = state.Ability,
            Inputs = state.Inputs,
            Returns = state.Returns,
            RequirementId = state.Requirement
        };
    }

    static SemanticWorkflowNodeKind ParseWorkflowNodeKind(string value) => value switch
    {
        "trigger" => SemanticWorkflowNodeKind.Trigger,
        "action" => SemanticWorkflowNodeKind.Action,
        "decision" => SemanticWorkflowNodeKind.Decision,
        "wait" => SemanticWorkflowNodeKind.Wait,
        "approval" => SemanticWorkflowNodeKind.Approval,
        "forEach" => SemanticWorkflowNodeKind.ForEach,
        "join" => SemanticWorkflowNodeKind.Join,
        "compute" => SemanticWorkflowNodeKind.Compute,
        _ => throw DiscriminatorError(value, "workflow node kind")
    };

    static SemanticWorkflowTriggerKind ParseWorkflowTriggerKind(string value) => value switch
    {
        "event" => SemanticWorkflowTriggerKind.Event,
        "stateEntered" => SemanticWorkflowTriggerKind.StateEntered,
        "schedule" => SemanticWorkflowTriggerKind.Schedule,
        "manual" => SemanticWorkflowTriggerKind.Manual,
        _ => throw DiscriminatorError(value, "workflow trigger kind")
    };

    static SemanticApproverKind ParseApproverKind(string value) => value switch
    {
        "persona" => SemanticApproverKind.Persona,
        "policy" => SemanticApproverKind.Policy,
        _ => throw DiscriminatorError(value, "approver kind")
    };

    static SemanticJoinMode ParseJoinMode(string value) => value switch
    {
        "all" => SemanticJoinMode.All,
        "any" => SemanticJoinMode.Any,
        "atLeast" => SemanticJoinMode.AtLeast,
        _ => throw DiscriminatorError(value, "join mode")
    };

    sealed class WorkflowNodeReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<WorkflowNodeReadState> Fields = new FieldTable<WorkflowNodeReadState>("workflow node")
            .Add("id", SemanticVersion.V76.Major, (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Id = Identifier(ref reader, property))
            .Add("name", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Name = String(ref reader, property))
            .Add("kind", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Kind = ParseWorkflowNodeKind(String(ref reader, property)))
            .Add("trigger", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Trigger = ParseWorkflowTriggerKind(String(ref reader, property)))
            .Add("event", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Event = Identifier(ref reader, property))
            .Add("stateMachine", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.StateMachine = String(ref reader, property))
            .Add("state", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.State = String(ref reader, property))
            .Add("every", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Every = Int64(ref reader, property))
            .Add("at", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.At = Int32(ref reader, property))
            .Add("onDayOfWeek", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.OnDayOfWeek = Int32(ref reader, property))
            .Add("onDayOfMonth", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.OnDayOfMonth = Int32(ref reader, property))
            .Add("command", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Command = Identifier(ref reader, property))
            .Add("maxAttempts", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.MaxAttempts = Int32(ref reader, property))
            .Add("attemptTimeout", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.AttemptTimeout = Int64(ref reader, property))
            .Add("retryDelay", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.RetryDelay = Int64(ref reader, property))
            .Add("condition", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Condition = Nested(ref reader, SemanticModelRead.Condition, property))
            .Add("whenTrue", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.WhenTrue = String(ref reader, property))
            .Add("whenFalse", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.WhenFalse = String(ref reader, property))
            .Add("duration", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Duration = Int64(ref reader, property))
            .Add("expiresAfter", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.ExpiresAfter = Int64(ref reader, property))
            .Add("approverKind", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.ApproverKind = ParseApproverKind(String(ref reader, property)))
            .Add("approver", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Approver = String(ref reader, property))
            .Add("items", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Items = Identifier(ref reader, property))
            .Add("maxParallel", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.MaxParallel = Int32(ref reader, property))
            .Add("joinMode", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.JoinMode = ParseJoinMode(String(ref reader, property)))
            .Add("joinCount", (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.JoinCount = Int32(ref reader, property))
            .Add("system", 51, (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.System = Identifier(ref reader, property))
            .Add("ability", 51, (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Ability = String(ref reader, property))
            .Add("inputs", 51, (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Inputs = Array(ref reader, (ref Utf8JsonReader item) => AbilityInput(ref item, state.SchemaVersion), property))
            .Add("returns", 51, (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Returns = Array(ref reader, AbilityField, property))
            .Add("requirement", 51, (ref Utf8JsonReader reader, WorkflowNodeReadState state, string property) => state.Requirement = String(ref reader, property));

        public SemanticId Id { get; set; }

        public string? Name { get; set; }

        public SemanticWorkflowNodeKind? Kind { get; set; }

        public SemanticWorkflowTriggerKind? Trigger { get; set; }

        public SemanticId Event { get; set; }

        public string? StateMachine { get; set; }

        public string? State { get; set; }

        public long? Every { get; set; }

        public int? At { get; set; }

        public int? OnDayOfWeek { get; set; }

        public int? OnDayOfMonth { get; set; }

        public SemanticId Command { get; set; }

        public int? MaxAttempts { get; set; }

        public long? AttemptTimeout { get; set; }

        public long? RetryDelay { get; set; }

        public SemanticCondition? Condition { get; set; }

        public string? WhenTrue { get; set; }

        public string? WhenFalse { get; set; }

        public long? Duration { get; set; }

        public long? ExpiresAfter { get; set; }

        public SemanticApproverKind? ApproverKind { get; set; }

        public string? Approver { get; set; }

        public SemanticId Items { get; set; }

        public int? MaxParallel { get; set; }

        public SemanticJoinMode? JoinMode { get; set; }

        public int? JoinCount { get; set; }

        public SemanticId System { get; set; }

        public string? Ability { get; set; }

        public ImmutableArray<SemanticAbilityInputMapping> Inputs { get; set; } = [];

        public ImmutableArray<SemanticAbilityField> Returns { get; set; } = [];

        public string? Requirement { get; set; }
    }
}
#pragma warning restore IDE0350
