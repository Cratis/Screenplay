// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { WorkflowEdgeSyntax, WorkflowNodeKind, WorkflowNodeSyntax, WorkflowSyntax } from '../Syntax/Lifecycles';
import { firstByName, LifecycleNames, reachableFrom } from './LifecycleValidation';
import { WorkflowReferences } from './LifecycleWorkflowReferences';
import { ParserContext } from './ParserContext';

const outlets: Record<Exclude<WorkflowNodeKind, 'Decide' | 'Compute'>, readonly string[]> = {
    Trigger: ['next'],
    Action: ['next', 'failed', 'refused'],
    Wait: ['resumed', 'expired'],
    Approval: ['approved', 'rejected', 'expired'],
    ForEach: ['each', 'completed'],
    Join: ['next'],
};
const reservedOutlets = new Set(Object.values(outlets).flat());
const usesAbilityOutlets = (node: WorkflowNodeSyntax): boolean => node.nodeKind === 'Compute' || (node.nodeKind === 'Action' && node.command?.includes('.') === true);
const needsExpiry = (node: WorkflowNodeSyntax): boolean => node.nodeKind === 'Approval' || (node.nodeKind === 'Wait' && node.duration === null);

interface WorkflowGraph {
    readonly workflow: WorkflowSyntax;
    readonly nodes: ReadonlyMap<string, WorkflowNodeSyntax>;
    readonly incoming: Map<string, number>;
}

export function validateWorkflow(workflow: WorkflowSyntax, names: LifecycleNames, context: ParserContext): void {
    const nodes = firstByName(workflow.nodes);
    const triggers = workflow.nodes.filter(node => node.nodeKind === 'Trigger');
    if (workflow.subject.length > 0 && !names.readModels.has(workflow.subject)) {
        context.error(DiagnosticCodes.UnknownWorkflowReference, `Workflow '${workflow.name}' is for read model '${workflow.subject}', which is not declared.`, workflow.directiveLocations?.for ?? workflow.location);
    }
    if (triggers.length === 0) {
        context.error(DiagnosticCodes.WorkflowWithoutTrigger, `Workflow '${workflow.name}' has no trigger, so nothing starts a run.`, workflow.location);
    }
    const graph = { workflow, nodes, incoming: new Map<string, number>() };
    const resultNodes = new Set(workflow.nodes.filter(usesAbilityOutlets).map(node => node.name));
    const references = new WorkflowReferences(workflow, names, context, resultNodes);
    for (const node of workflow.nodes) {
        references.validate(node);
        validateEdges(node, graph, context);
        validateRequirements(node, context);
    }
    validateReachability(graph, triggers, context);
    validateJoins(graph, context);
}

function validateReachability(graph: WorkflowGraph, triggers: readonly WorkflowNodeSyntax[], context: ParserContext): void {
    const { workflow, nodes } = graph;
    const reached = reachableFrom(triggers.map(node => node.name), current => nodes.get(current)!.edges.map(edge => edge.target).filter(target => nodes.has(target)));
    for (const node of workflow.nodes) {
        if (!reached.has(node.name)) context.warning(DiagnosticCodes.UnreachableWorkflowNode, `Node '${node.name}' of workflow '${workflow.name}' can never be reached from a trigger.`, node.location);
    }
}

function validateJoins(graph: WorkflowGraph, context: ParserContext): void {
    for (const node of graph.workflow.nodes) {
        if (node.nodeKind === 'Join' && graph.incoming.get(node.name) === 1) {
            context.information(DiagnosticCodes.WorkflowJoinWithOneBranch, `Join '${node.name}' has a single incoming branch, so it joins nothing.`, node.location);
        }
    }
}

function validateEdges(node: WorkflowNodeSyntax, graph: WorkflowGraph, context: ParserContext): void {
    const seen = new Set<string>();
    for (const edge of node.edges) {
        if (seen.has(edge.outlet)) context.error(DiagnosticCodes.InvalidWorkflowDeclaration, `Node '${node.name}' leaves by outlet '${edge.outlet}' more than once.`, edge.location);
        seen.add(edge.outlet);
        validateOutlet(node, edge, context);
        validateTarget(node, edge, graph, context);
    }
}

function validateOutlet(node: WorkflowNodeSyntax, edge: WorkflowEdgeSyntax, context: ParserContext): void {
    if (node.nodeKind === 'Decide') {
        if (reservedOutlets.has(edge.outlet)) {
            context.error(DiagnosticCodes.UnknownWorkflowOutlet, `Outlet '${edge.outlet}' is reserved for other node kinds; a decide node names its own outlets.`, edge.location);
        }
        if (edge.target.length === 0) {
            context.error(DiagnosticCodes.WorkflowDecisionOutletWithoutTarget, `Outlet '${edge.outlet}' of decide node '${node.name}' leads nowhere.`, edge.location);
        }
        return;
    }
    // Invocation validation owns the declared outlets of compute and ability-action nodes.
    const allowed = node.nodeKind === 'Compute' || usesAbilityOutlets(node) ? undefined : outlets[node.nodeKind];
    if (allowed !== undefined && !allowed.includes(edge.outlet)) {
        context.error(DiagnosticCodes.UnknownWorkflowOutlet, `A ${node.nodeKind.toLowerCase()} node has no outlet '${edge.outlet}'; its outlets are ${allowed.join(', ')}.`, edge.location);
        return;
    }
    if (edge.target.length === 0) {
        context.error(DiagnosticCodes.InvalidWorkflowDeclaration, `Outlet '${edge.outlet}' of node '${node.name}' needs a target: '${edge.outlet} -> <Node>'.`, edge.location);
    }
}

function validateTarget(node: WorkflowNodeSyntax, edge: WorkflowEdgeSyntax, graph: WorkflowGraph, context: ParserContext): void {
    if (edge.target.length === 0) return;
    const target = graph.nodes.get(edge.target);
    if (target === undefined) {
        context.error(DiagnosticCodes.UnknownWorkflowNode, `Outlet '${edge.outlet}' of node '${node.name}' leads to '${edge.target}', which workflow '${graph.workflow.name}' does not declare.`, edge.location);
        return;
    }
    graph.incoming.set(edge.target, (graph.incoming.get(edge.target) ?? 0) + 1);
    if (target.nodeKind === 'Trigger') {
        context.error(DiagnosticCodes.InvalidWorkflowDeclaration, `Trigger '${target.name}' starts a run; no edge can lead to it.`, edge.location);
    }
}

function validateRequirements(node: WorkflowNodeSyntax, context: ParserContext): void {
    if (node.nodeKind === 'Decide' && node.edges.length !== 2) {
        context.error(DiagnosticCodes.WorkflowDecisionOutletWithoutTarget, `Decide node '${node.name}' needs exactly two outlets: the first is taken when the condition holds, the second when it does not.`, node.location);
    }
    if (needsExpiry(node) && node.expiresAfter === null) {
        context.warning(DiagnosticCodes.WorkflowWithoutExpiry, `${node.nodeKind === 'Approval' ? 'Approval' : 'Wait'} '${node.name}' has no 'expires after', so a run can wait forever.`, node.location);
    }
}
