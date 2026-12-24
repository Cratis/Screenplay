// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { StateEntrySyntax, StateMachineSyntax, StateSyntax } from '../Syntax/Lifecycles';
import { firstByName, knowsShortOrFullName, LifecycleNames, reachableFrom } from './LifecycleValidation';
import { ParserContext } from './ParserContext';

interface StateGraph {
    readonly machine: StateMachineSyntax;
    readonly byName: ReadonlyMap<string, StateSyntax>;
}

export function validateStateMachine(machine: StateMachineSyntax, names: LifecycleNames, context: ParserContext): void {
    const states = machine.states.filter(state => state.name.length > 0);
    const byName = firstByName(states);
    const initial = states.filter(state => state.isInitial);
    if (machine.follows.length > 0 && !names.readModels.has(machine.follows)) {
        context.error(DiagnosticCodes.UnknownStateMachineReference, `State machine '${machine.name}' follows read model '${machine.follows}', which is not declared.`, machine.directiveLocations?.follows ?? machine.location);
    }
    if (initial.length !== 1) {
        context.error(DiagnosticCodes.StateMachineInitialState, `State machine '${machine.name}' must declare exactly one initial state; it declares ${initial.length}.`, machine.location);
    }
    const graph = { machine, byName };
    for (const state of states) validateState(graph, state, names, context);
    if (initial.length === 1) validateReachability(graph, states, initial[0], context);
}

function validateReachability({ machine, byName }: StateGraph, states: readonly StateSyntax[], initial: StateSyntax, context: ParserContext): void {
    const reached = reachableFrom([initial.name], current => byName.get(current)!.transitions.map(transition => transition.target).filter(target => byName.has(target)));
    for (const state of states) {
        if (!reached.has(state.name)) context.warning(DiagnosticCodes.UnreachableState, `State '${state.name}' of '${machine.name}' can never be reached from the initial state.`, state.location);
    }
}

function validateState(graph: StateGraph, state: StateSyntax, names: LifecycleNames, context: ParserContext): void {
    const { machine } = graph;
    if (state.isFinal && state.transitions.length > 0) {
        context.error(DiagnosticCodes.FinalStateWithTransitions, `Final state '${state.name}' of '${machine.name}' cannot have transitions out.`, state.transitions[0].location);
    }
    if (!state.isFinal && state.transitions.length === 0) {
        context.warning(DiagnosticCodes.StateWithNoWayOut, `State '${state.name}' of '${machine.name}' is not final and has no transition out.`, state.location);
    }
    validateEntries(machine, state, names, context);
    validateTransitions(graph, state, names, context);
}

function validateEntries(machine: StateMachineSyntax, state: StateSyntax, names: LifecycleNames, context: ParserContext): void {
    for (const entry of state.entering) {
        if (entry.entryKind === 'Send' && !knowsShortOrFullName(names.commands, entry.target)) {
            context.error(DiagnosticCodes.UnknownStateMachineReference, `State '${state.name}' enters command '${entry.target}', which is not declared.`, entry.location);
        }
        if (entry.entryKind === 'Start') validateStart(machine, state, entry, names, context);
    }
}

function validateStart(machine: StateMachineSyntax, state: StateSyntax, entry: StateEntrySyntax, names: LifecycleNames, context: ParserContext): void {
    const workflow = names.application.workflows?.find(candidate => candidate.name === entry.target);
    if (!workflow) {
        context.error(DiagnosticCodes.UnknownStateMachineReference, `State '${state.name}' enters workflow '${entry.target}', which is not declared.`, entry.location);
        return;
    }
    const triggers = workflow.nodes.filter(node => node.nodeKind === 'Trigger');
    const accepted = triggers.some(trigger => trigger.triggerKind === 'Manual' ||
        (trigger.triggerKind === 'StateEntered' && trigger.stateMachine === machine.name && trigger.state === state.name));
    // A workflow without any trigger is already reported on the workflow itself.
    if (triggers.length > 0 && !accepted) {
        context.warning(DiagnosticCodes.WorkflowStartWithoutTrigger, `State '${state.name}' of '${machine.name}' starts workflow '${entry.target}', which has no trigger for that start - add 'trigger when ${machine.name} enters ${state.name}' or a manual trigger to the workflow.`, entry.location);
    }
}

function validateTransitions({ machine, byName }: StateGraph, state: StateSyntax, names: LifecycleNames, context: ParserContext): void {
    const unguarded = new Set<string>();
    for (const transition of state.transitions) {
        if (!knowsShortOrFullName(names.events, transition.event)) {
            context.error(DiagnosticCodes.UnknownStateMachineReference, `Transition of state '${state.name}' is on event '${transition.event}', which is not declared.`, transition.location);
        }
        if (!byName.has(transition.target)) {
            context.error(DiagnosticCodes.UnknownState, `Transition on '${transition.event}' leads to state '${transition.target}', which '${machine.name}' does not declare.`, transition.location);
        }
        if (transition.when !== null) {
            names.checkCondition(transition.when, machine.follows, transition.location, context);
        } else {
            if (unguarded.has(transition.event)) context.error(DiagnosticCodes.AmbiguousStateTransitions, `State '${state.name}' has two unguarded transitions on '${transition.event}'; the second can never be taken.`, transition.location);
            unguarded.add(transition.event);
        }
    }
}
