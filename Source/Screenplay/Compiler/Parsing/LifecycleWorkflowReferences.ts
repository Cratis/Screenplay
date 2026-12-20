// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { WorkflowNodeSyntax, WorkflowSyntax } from '../Syntax/Lifecycles';
import { knowsShortOrFullName, LifecycleNames } from './LifecycleValidation';
import { ParserContext } from './ParserContext';

export class WorkflowReferences {
    constructor(readonly workflow: WorkflowSyntax, readonly names: LifecycleNames, readonly context: ParserContext, readonly resultNodes: ReadonlySet<string>) { }

    validate(node: WorkflowNodeSyntax): void {
        if (node.event !== null && !knowsShortOrFullName(this.names.events, node.event)) this.unknownReference(node, 'event', node.event);
        this.validateCommand(node);
        if (node.stateMachine !== null) this.validateStateMachine(node, node.stateMachine);
        if (node.by !== null && !this.names.approvers.has(node.by)) this.unknownReference(node, 'persona or policy', node.by);
        if (node.condition !== null) this.names.checkCondition(node.condition, this.workflow.subject, node.location, this.context, this.resultNodes);
        if (node.items !== null) this.validateCollection(node, node.items);
    }

    private validateCommand(node: WorkflowNodeSyntax): void {
        if (node.command === null || node.command.includes('.')) return;
        if (!this.names.commands.has(node.command)) this.unknownReference(node, 'command', node.command);
    }

    private validateStateMachine(node: WorkflowNodeSyntax, machineName: string): void {
        const machine = this.names.application.stateMachines?.find(candidate => candidate.name === machineName);
        if (machine === undefined) {
            this.unknownReference(node, 'state machine', machineName);
        } else if (node.state !== null && !machine.states.some(candidate => candidate.name === node.state)) {
            this.context.error(DiagnosticCodes.UnknownState, `Trigger '${node.name}' waits for state '${node.state}', which state machine '${machineName}' does not declare.`, node.location);
        } else if (subjectsDiffer(machine.follows, this.workflow.subject)) {
            this.context.error(DiagnosticCodes.UnknownWorkflowReference, `Trigger '${node.name}' uses state machine '${machineName}', which follows '${machine.follows}', but workflow '${this.workflow.name}' is for '${this.workflow.subject}'.`, node.location);
        }
    }

    private validateCollection(node: WorkflowNodeSyntax, items: string): void {
        const model = this.names.shapes.get(this.workflow.subject);
        if (model === undefined) return;
        const property = model.properties.find(candidate => candidate.name === items);
        if (property === undefined) {
            this.context.error(DiagnosticCodes.UnknownConditionProperty, `Foreach '${node.name}' iterates '${items}', which read model '${this.workflow.subject}' does not have.`, node.location);
        } else if (!property.type.isCollection) {
            this.context.error(DiagnosticCodes.UnknownWorkflowReference, `Foreach '${node.name}' iterates '${items}', which is not a collection.`, node.location);
        }
    }

    private unknownReference(node: WorkflowNodeSyntax, kind: string, name: string): void {
        this.context.error(DiagnosticCodes.UnknownWorkflowReference, `Node '${node.name}' of workflow '${this.workflow.name}' names ${kind} '${name}', which is not declared.`, node.location);
    }
}

const subjectsDiffer = (model: string, subject: string): boolean => model.length > 0 && subject.length > 0 && model !== subject;
