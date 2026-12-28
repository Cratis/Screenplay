// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Syntax;

namespace Cratis.Screenplay.Parsing;

internal sealed partial class LifecycleValidator
{
    void ValidateStateMachine(StateMachineSyntax machine)
    {
        var states = machine.States.Where(state => state.Name.Length > 0).ToArray();
        var stateNames = states.Select(state => state.Name).ToHashSet(StringComparer.Ordinal);
        if (machine.Follows.Length > 0 && !_names.ReadModels.Contains(machine.Follows))
        {
            _context.Error(DiagnosticCodes.UnknownStateMachineReference, $"State machine '{machine.Name}' follows read model '{machine.Follows}', which is not declared.", machine.DirectiveLocations.GetValueOrDefault("follows", machine.Location));
        }

        if (states.Count(state => state.IsInitial) != 1)
        {
            _context.Error(DiagnosticCodes.StateMachineInitialState, $"State machine '{machine.Name}' must declare exactly one initial state; it declares {states.Count(state => state.IsInitial)}.", machine.Location);
        }

        foreach (var state in states)
        {
            ValidateState(machine, state, stateNames);
        }

        if (states.Count(state => state.IsInitial) == 1)
        {
            WarnOnUnreachableStates(machine, states, stateNames);
        }
    }

    void WarnOnUnreachableStates(StateMachineSyntax machine, StateSyntax[] states, HashSet<string> stateNames)
    {
        var byName = states.GroupBy(state => state.Name, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var reached = ReachableFrom(
            [states.Single(state => state.IsInitial).Name],
            current => byName[current].Transitions.Select(transition => transition.Target).Where(stateNames.Contains));
        foreach (var state in states.Where(state => !reached.Contains(state.Name)))
        {
            _context.Warning(DiagnosticCodes.UnreachableState, $"State '{state.Name}' of '{machine.Name}' can never be reached from the initial state.", state.Location);
        }
    }

    void ValidateState(StateMachineSyntax machine, StateSyntax state, HashSet<string> stateNames)
    {
        if (state.IsFinal && state.Transitions.Any())
        {
            _context.Error(DiagnosticCodes.FinalStateWithTransitions, $"Final state '{state.Name}' of '{machine.Name}' cannot have transitions out.", state.Transitions.First().Location);
        }

        if (!state.IsFinal && !state.Transitions.Any())
        {
            _context.Warning(DiagnosticCodes.StateWithNoWayOut, $"State '{state.Name}' of '{machine.Name}' is not final and has no transition out.", state.Location);
        }

        foreach (var entry in state.Entering.Where(entry => entry.EntryKind is StateEntryKind.Send or StateEntryKind.Start))
        {
            ValidateEntry(machine, state, entry);
        }

        var unguarded = new HashSet<string>(StringComparer.Ordinal);
        foreach (var transition in state.Transitions)
        {
            ValidateTransition(machine, state, stateNames, transition);
            if (transition.When is { } condition)
            {
                CheckCondition(condition, machine.Follows, transition.Location);
            }
            else if (!unguarded.Add(transition.Event))
            {
                _context.Error(DiagnosticCodes.AmbiguousStateTransitions, $"State '{state.Name}' has two unguarded transitions on '{transition.Event}'; the second can never be taken.", transition.Location);
            }
        }
    }

    void ValidateEntry(StateMachineSyntax machine, StateSyntax state, StateEntrySyntax entry)
    {
        var known = entry.EntryKind == StateEntryKind.Send
            ? _names.Commands.Contains(entry.Target) || _names.Commands.Contains(Short(entry.Target))
            : _application.Workflows.Any(workflow => workflow.Name == entry.Target);
        if (!known)
        {
            _context.Error(DiagnosticCodes.UnknownStateMachineReference, $"State '{state.Name}' enters {(entry.EntryKind == StateEntryKind.Send ? "command" : "workflow")} '{entry.Target}', which is not declared.", entry.Location);
        }
        else if (entry.EntryKind == StateEntryKind.Start)
        {
            WarnOnStartWithoutTrigger(machine, state, entry);
        }
    }

    void WarnOnStartWithoutTrigger(StateMachineSyntax machine, StateSyntax state, StateEntrySyntax entry)
    {
        var triggers = _application.Workflows.First(workflow => workflow.Name == entry.Target).Nodes.Where(node => node.NodeKind == WorkflowNodeKind.Trigger).ToArray();

        // A workflow without any trigger is already reported on the workflow itself.
        if (triggers.Length == 0 || triggers.Any(AcceptsStart)) return;

        _context.Warning(DiagnosticCodes.WorkflowStartWithoutTrigger, $"State '{state.Name}' of '{machine.Name}' starts workflow '{entry.Target}', which has no trigger for that start - add 'trigger when {machine.Name} enters {state.Name}' or a manual trigger to the workflow.", entry.Location);

        bool AcceptsStart(WorkflowNodeSyntax trigger) =>
            trigger.TriggerKind == WorkflowTriggerKind.Manual ||
            (trigger.TriggerKind == WorkflowTriggerKind.StateEntered && trigger.StateMachine == machine.Name && trigger.State == state.Name);
    }

    void ValidateTransition(StateMachineSyntax machine, StateSyntax state, HashSet<string> stateNames, StateTransitionSyntax transition)
    {
        if (!KnownEvent(transition.Event))
        {
            _context.Error(DiagnosticCodes.UnknownStateMachineReference, $"Transition of state '{state.Name}' is on event '{transition.Event}', which is not declared.", transition.Location);
        }

        if (!stateNames.Contains(transition.Target))
        {
            _context.Error(DiagnosticCodes.UnknownState, $"Transition on '{transition.Event}' leads to state '{transition.Target}', which '{machine.Name}' does not declare.", transition.Location);
        }
    }
}
