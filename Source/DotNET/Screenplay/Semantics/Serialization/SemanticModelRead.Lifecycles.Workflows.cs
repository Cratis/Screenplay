// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;

namespace Cratis.Screenplay.Semantics.Serialization;

#pragma warning disable IDE0350 // Explicit ref reader parameters keep version-aware parsing delegates clear.
internal static partial class SemanticModelRead
{
    internal static SemanticWorkflow Workflow(ref Utf8JsonReader reader, uint schemaVersion)
    {
        Object(ref reader, "workflow");
        var state = new WorkflowReadState(schemaVersion);
        WorkflowReadState.Fields.Read(ref reader, state);

        Required(state.Name is not null && state.Subject.IsSet && !state.Nodes.IsDefault && !state.Edges.IsDefault, "workflow");
        return new(state.Name!, state.Subject, state.Nodes, state.Edges) { Id = state.Id, Specifications = state.Specifications };
    }

    static SemanticWorkflowEdge WorkflowEdge(ref Utf8JsonReader reader)
    {
        Object(ref reader, "workflow edge");
        var state = new WorkflowEdgeReadState();
        WorkflowEdgeReadState.Fields.Read(ref reader, state);

        Required(state.From is not null && state.Outlet is not null && state.To is not null, "workflow edge");
        return new(state.From!, state.Outlet!, state.To!);
    }

    static ImmutableArray<SemanticWorkflow> WithWorkflowIdentities(string applicationName, ImmutableArray<SemanticWorkflow> workflows)
    {
        if (workflows.IsDefaultOrEmpty) return workflows;

        // Historical ESM holds the application name but not its catalog application identity.
        var application = ApplicationIdentity.Create(applicationName);
        return [.. workflows.Select(workflow => workflow with
        {
            Id = workflow.Id.IsSet ? workflow.Id : SemanticId.Create(SemanticAddress.ForWorkflow(application, workflow.Name)),
            Nodes = [.. workflow.Nodes.Select(node => node.Id.IsSet
                ? node
                : node with { Id = SemanticId.Create(SemanticAddress.ForWorkflowNode(application, workflow.Name, node.Name)) })]
        })];
    }

    sealed class WorkflowReadState(uint schemaVersion) : ReadState(schemaVersion)
    {
        public static readonly FieldTable<WorkflowReadState> Fields = new FieldTable<WorkflowReadState>("workflow")
            .Add("id", SemanticVersion.V76.Major, (ref Utf8JsonReader reader, WorkflowReadState state, string property) => state.Id = Identifier(ref reader, property))
            .Add("name", (ref Utf8JsonReader reader, WorkflowReadState state, string property) => state.Name = String(ref reader, property))
            .Add("subject", (ref Utf8JsonReader reader, WorkflowReadState state, string property) => state.Subject = Identifier(ref reader, property))
            .Add("nodes", (ref Utf8JsonReader reader, WorkflowReadState state, string property) => state.Nodes = Array(ref reader, (ref Utf8JsonReader item) => WorkflowNode(ref item, state.SchemaVersion), property))
            .Add("edges", (ref Utf8JsonReader reader, WorkflowReadState state, string property) => state.Edges = Array(ref reader, WorkflowEdge, property))
            .Add("specifications", (ref Utf8JsonReader reader, WorkflowReadState state, string property) => state.Specifications = Array(ref reader, (ref Utf8JsonReader item) => LifecycleSpecification(ref item, state.SchemaVersion), property));

        public SemanticId Id { get; set; }

        public string? Name { get; set; }

        public SemanticId Subject { get; set; }

        public ImmutableArray<SemanticWorkflowNode> Nodes { get; set; }

        public ImmutableArray<SemanticWorkflowEdge> Edges { get; set; }

        public ImmutableArray<SemanticLifecycleSpecification> Specifications { get; set; } = ImmutableArray<SemanticLifecycleSpecification>.Empty;
    }

    sealed class WorkflowEdgeReadState() : ReadState(0)
    {
        public static readonly FieldTable<WorkflowEdgeReadState> Fields = new FieldTable<WorkflowEdgeReadState>("workflow edge")
            .Add("from", (ref Utf8JsonReader reader, WorkflowEdgeReadState state, string property) => state.From = String(ref reader, property))
            .Add("outlet", (ref Utf8JsonReader reader, WorkflowEdgeReadState state, string property) => state.Outlet = String(ref reader, property))
            .Add("to", (ref Utf8JsonReader reader, WorkflowEdgeReadState state, string property) => state.To = String(ref reader, property));

        public string? From { get; set; }

        public string? Outlet { get; set; }

        public string? To { get; set; }
    }
}
#pragma warning restore IDE0350
