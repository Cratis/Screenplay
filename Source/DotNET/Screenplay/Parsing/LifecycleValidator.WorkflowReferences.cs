// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal sealed partial class LifecycleValidator
{
    bool UnknownLocalCommand(string command) =>
        !command.Contains('.', StringComparison.Ordinal) && !_names.Commands.Contains(command) && !_names.Commands.Contains(Short(command));

    bool UnknownPersonaOrPolicy(string name) =>
        !(_application.Personas ?? []).Any(persona => persona.Name == name) && !_names.Policies.Contains(name);

    void ValidateReferences(WorkflowSyntax workflow, WorkflowNodeSyntax node)
    {
        if (node.Event is { } @event && !KnownEvent(@event))
        {
            UnknownReference(workflow, node, "event", @event);
        }

        if (node.Command is { } command && UnknownLocalCommand(command))
        {
            UnknownReference(workflow, node, "command", command);
        }

        if (node.StateMachine is { } machineName)
        {
            ValidateStateMachineReference(workflow, node, machineName);
        }

        if (node.By is { } by && UnknownPersonaOrPolicy(by))
        {
            UnknownReference(workflow, node, "persona or policy", by);
        }

        if (node.Condition is { } condition)
        {
            CheckConditionReferences(condition, workflow, node);
        }

        if (node.Items is { } items && _readModels.TryGetValue(workflow.Subject, out var model))
        {
            ValidateCollectionReference(workflow, node, items, model);
        }
    }

    void ValidateStateMachineReference(WorkflowSyntax workflow, WorkflowNodeSyntax node, string machineName)
    {
        var machine = _application.StateMachines.FirstOrDefault(candidate => candidate.Name == machineName);
        if (machine is null)
        {
            UnknownReference(workflow, node, "state machine", machineName);
        }
        else if (node.State is { } state && machine.States.All(candidate => candidate.Name != state))
        {
            _context.Error(DiagnosticCodes.UnknownState, $"Trigger '{node.Name}' waits for state '{state}', which state machine '{machineName}' does not declare.", node.Location);
        }
        else if (machine.Follows.Length > 0 && workflow.Subject.Length > 0 && machine.Follows != workflow.Subject)
        {
            _context.Error(DiagnosticCodes.UnknownWorkflowReference, $"Trigger '{node.Name}' uses state machine '{machineName}', which follows '{machine.Follows}', but workflow '{workflow.Name}' is for '{workflow.Subject}'.", node.Location);
        }
    }

    void ValidateCollectionReference(WorkflowSyntax workflow, WorkflowNodeSyntax node, string items, ReadModelSyntax model)
    {
        var property = model.Properties.FirstOrDefault(candidate => candidate.Name == items);
        if (property is null) _context.Error(DiagnosticCodes.UnknownConditionProperty, $"Foreach '{node.Name}' iterates '{items}', which read model '{workflow.Subject}' does not have.", node.Location);
        else if (!property.Type.IsCollection) _context.Error(DiagnosticCodes.UnknownWorkflowReference, $"Foreach '{node.Name}' iterates '{items}', which is not a collection.", node.Location);
    }

    void UnknownReference(WorkflowSyntax workflow, WorkflowNodeSyntax node, string kind, string name) =>
        _context.Error(DiagnosticCodes.UnknownWorkflowReference, $"Node '{node.Name}' of workflow '{workflow.Name}' names {kind} '{name}', which is not declared.", node.Location);

    void CheckConditionReferences(ConditionSyntax condition, WorkflowSyntax workflow, WorkflowNodeSyntax node) =>
        CheckCondition(
            condition,
            workflow.Subject,
            node.Location,
            workflow.Nodes
                .Where(UsesAbilityOutlets)
                .Select(candidate => candidate.Name)
                .ToHashSet(StringComparer.Ordinal));
}
