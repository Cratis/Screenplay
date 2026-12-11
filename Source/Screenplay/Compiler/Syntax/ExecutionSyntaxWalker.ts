// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CommandSyntax } from './Commands';
import type { EventSyntax } from './Declarations';
import type { ConcurrencySyntax, ReducerRuleSyntax, ReducerSyntax, TriggerDataSyntax } from './DependencySources';
import type { CommandStreamSyntax, EventSourceSyntax, EventStreamSyntax } from './EventSources';
import type { EventStreamIdPartSyntax } from './EventStreamIdPartSyntax';
import type { HandlerSyntax } from './Implementations';
import type { InvocationRefusalSyntax } from './InvocationRefusalSyntax';
import type { StateEntrySyntax, StateMachineSyntax, StateSyntax, StateTransitionSyntax, WorkflowEdgeSyntax, WorkflowNodeSyntax, WorkflowSyntax } from './Lifecycles';
import type { ObserverFilterSyntax } from './ObserverFilterSyntax';
import type { AbilityOutcomeSyntax, AbilitySyntax, OperationPhaseSyntax, OperationSyntax, SecretSyntax, SystemActivationSyntax, SystemExtensionSyntax, SystemSettingSyntax, SystemSyntax } from './Operations';
import type { PossibleEventsSyntax } from './PossibleEventsSyntax';
import type { PossibleEventSyntax } from './PossibleEventSyntax';
import type { InvocationBranchSyntax, InvokesSyntax, ProducesSyntax, ReactionSyntax, ReactionTriggerSyntax, TriggerSourceSyntax } from './Reactions';
import type { ReactionIdentitySyntax } from './ReactionIdentitySyntax';
import type { CommandResponseSyntax, PropertyResponseSourceSyntax, RecordCommandResponseSyntax, ResponseFieldSyntax, ScalarCommandResponseSyntax } from './Responses';
import { SpecificationSyntaxWalker } from './SpecificationSyntaxWalker';

/** Walks commands, event production and processes driven by events. */
export abstract class ExecutionSyntaxWalker extends SpecificationSyntaxWalker {
    visitCommand(syntax: CommandSyntax): void {
        this.visitNode(syntax);
        this.walkCommandInputs(syntax);
        syntax.validations.forEach(node => this.visitValidate(node));
        syntax.produces.forEach(node => this.visitProduces(node));
        if (syntax.handler != null) this.visitHandler(syntax.handler);
        if (syntax.response != null) this.visitCommandResponse(syntax.response);
    }

    private walkCommandInputs(syntax: CommandSyntax): void {
        syntax.available?.forEach(node => this.visitAvailable(node));
        syntax.properties.forEach(node => this.visitProperty(node));
        if (syntax.authorize !== null) this.visitAuthorize(syntax.authorize);
        if (syntax.stream != null) this.visitCommandStream(syntax.stream);
        if (syntax.calendar != null) this.visitCommandCalendar(syntax.calendar);
        syntax.streamCandidates?.forEach(candidate => this.visitCommandStream(candidate));
    }

    visitEvent(syntax: EventSyntax): void {
        this.visitNode(syntax);
        syntax.properties.forEach(node => this.visitProperty(node));
        syntax.tags.forEach(node => this.visitTag(node));
    }

    visitEventSource(syntax: EventSourceSyntax): void {
        this.visitNode(syntax);
        if (syntax.identifier !== null) this.visitTypeRef(syntax.identifier);
        syntax.streams.forEach(stream => this.visitEventStream(stream));
    }
    visitEventStream(syntax: EventStreamSyntax): void {
        this.visitNode(syntax);
        if (syntax.streamId !== null) this.visitTypeRef(syntax.streamId);
        syntax.streamIdParts.forEach(part => this.visitEventStreamIdPart(part));
    }
    visitEventStreamIdPart(syntax: EventStreamIdPartSyntax): void {
        this.visitNode(syntax);
        this.visitTypeRef(syntax.type);
    }
    visitObserverFilter(syntax: ObserverFilterSyntax): void { this.visitNode(syntax); }

    visitCommandStream(syntax: CommandStreamSyntax): void {
        this.visitNode(syntax);
        if (syntax.streamId !== null) this.visitPropertyMapping(syntax.streamId);
        syntax.streamIdParts.forEach(part => this.visitPropertyMapping(part));
        if (syntax.propertyCandidate !== null) this.visitProperty(syntax.propertyCandidate);
    }

    visitSystem(syntax: SystemSyntax): void {
        this.visitNode(syntax);
        syntax.abilities.forEach(ability => this.visitAbility(ability));
        if (syntax.extension !== undefined) this.visitSystemExtension(syntax.extension);
        (syntax.settings ?? []).forEach(setting => this.visitSystemSetting(setting));
        if (syntax.activation !== undefined) this.visitSystemActivation(syntax.activation);
    }
    visitSecret(syntax: SecretSyntax): void { this.visitNode(syntax); }
    visitSystemExtension(syntax: SystemExtensionSyntax): void { this.visitNode(syntax); }
    visitSystemSetting(syntax: SystemSettingSyntax): void { this.visitNode(syntax); }
    visitSystemActivation(syntax: SystemActivationSyntax): void { this.visitNode(syntax); }
    visitAbility(syntax: AbilitySyntax): void {
        this.visitNode(syntax);
        syntax.inputs.forEach(input => this.visitProperty(input));
        syntax.returns.forEach(returned => this.visitProperty(returned));
        syntax.outcomes.forEach(outcome => this.visitAbilityOutcome(outcome));
        if (syntax.implementation !== null) this.visitImplementation(syntax.implementation);
        if (syntax.file !== null) this.visitFileReference(syntax.file);
        if (syntax.code !== null) this.visitCodeBlock(syntax.code);
    }
    visitAbilityOutcome(syntax: AbilityOutcomeSyntax): void { this.visitNode(syntax); }

    visitStateMachine(syntax: StateMachineSyntax): void {
        this.visitNode(syntax);
        syntax.states.forEach(node => this.visitState(node));
        syntax.specifications.forEach(node => this.visitLifecycleSpecification(node));
    }

    visitState(syntax: StateSyntax): void {
        this.visitNode(syntax);
        syntax.entering.forEach(node => this.visitStateEntry(node));
        syntax.transitions.forEach(node => this.visitStateTransition(node));
    }

    visitStateEntry(syntax: StateEntrySyntax): void {
        this.visitNode(syntax);
        syntax.mappings?.forEach(node => this.visitPropertyMapping(node));
        if (syntax.file != null) this.visitFileReference(syntax.file);
        if (syntax.code != null) this.visitCodeBlock(syntax.code);
    }

    visitStateTransition(syntax: StateTransitionSyntax): void {
        this.visitNode(syntax);
        if (syntax.when !== null) this.visitCondition(syntax.when);
    }

    visitWorkflow(syntax: WorkflowSyntax): void {
        this.visitNode(syntax);
        syntax.nodes.forEach(node => this.visitWorkflowNode(node));
        syntax.specifications.forEach(node => this.visitLifecycleSpecification(node));
    }

    visitWorkflowNode(syntax: WorkflowNodeSyntax): void {
        this.visitNode(syntax);
        this.walkWorkflowImplementation(syntax);
        this.walkWorkflowTiming(syntax);
        if (syntax.condition !== null) this.visitCondition(syntax.condition);
        if (syntax.duration !== null) this.visitNode(syntax.duration);
        if (syntax.expiresAfter !== null) this.visitNode(syntax.expiresAfter);
        syntax.edges.forEach(node => this.visitWorkflowEdge(node));
    }

    private walkWorkflowImplementation(syntax: WorkflowNodeSyntax): void {
        syntax.mappings?.forEach(node => this.visitPropertyMapping(node));
        syntax.returns?.forEach(node => this.visitProperty(node));
        if (syntax.file != null) this.visitFileReference(syntax.file);
        if (syntax.code != null) this.visitCodeBlock(syntax.code);
    }

    private walkWorkflowTiming(syntax: WorkflowNodeSyntax): void {
        if (syntax.schedule !== null) this.visitNode(syntax.schedule);
        if (syntax.timeout !== null) this.visitNode(syntax.timeout);
        if (syntax.retryAfter !== null) this.visitNode(syntax.retryAfter);
    }

    visitWorkflowEdge(syntax: WorkflowEdgeSyntax): void { this.visitNode(syntax); }

    visitOperation(syntax: OperationSyntax): void {
        this.visitNode(syntax);
        syntax.inputs.forEach(input => this.visitProperty(input));
        if (syntax.execute !== null) this.visitOperationPhase(syntax.execute);
        if (syntax.compensate !== null) this.visitOperationPhase(syntax.compensate);
    }
    visitOperationPhase(syntax: OperationPhaseSyntax): void {
        this.visitNode(syntax);
        if (syntax.implementation !== null) this.visitImplementation(syntax.implementation);
        if (syntax.file !== null) this.visitFileReference(syntax.file);
        if (syntax.code !== null) this.visitCodeBlock(syntax.code);
        syntax.invocations?.forEach(node => this.visitInvokes(node));
    }

    visitHandler(syntax: HandlerSyntax): void {
        this.visitNode(syntax);
        if (syntax.possibleEvents != null) this.visitPossibleEvents(syntax.possibleEvents);
        if (syntax.implementation != null) this.visitImplementation(syntax.implementation);
        if (syntax.file !== null) this.visitFileReference(syntax.file);
        if (syntax.code !== null) this.visitCodeBlock(syntax.code);
    }

    visitPossibleEvents(syntax: PossibleEventsSyntax): void {
        this.visitNode(syntax);
        syntax.events.forEach(entry => this.visitPossibleEvent(entry));
    }

    visitPossibleEvent(syntax: PossibleEventSyntax): void {
        this.visitNode(syntax);
        if (syntax.stream !== null) this.visitCommandStream(syntax.stream);
        syntax.tags.forEach(tag => this.visitTag(tag));
    }

    visitCommandResponse(syntax: CommandResponseSyntax): void {
        if (syntax.kind === 'ScalarCommandResponseSyntax') this.visitScalarCommandResponse(syntax);
        else this.visitRecordCommandResponse(syntax);
    }

    visitScalarCommandResponse(syntax: ScalarCommandResponseSyntax): void {
        this.visitNode(syntax);
        this.visitPropertyResponseSource(syntax.source);
    }

    visitRecordCommandResponse(syntax: RecordCommandResponseSyntax): void {
        this.visitNode(syntax);
        syntax.fields.forEach(field => this.visitResponseField(field));
    }

    visitResponseField(syntax: ResponseFieldSyntax): void {
        this.visitNode(syntax);
        if (syntax.type !== null) this.visitTypeRef(syntax.type);
        this.visitPropertyResponseSource(syntax.source);
    }

    visitPropertyResponseSource(syntax: PropertyResponseSourceSyntax): void {
        this.visitNode(syntax);
    }

    visitReaction(syntax: ReactionSyntax): void {
        this.visitNode(syntax);
        if (syntax.from != null) this.visitObserverFilter(syntax.from);
        if (syntax.runsAs != null) this.visitReactionIdentity(syntax.runsAs);
        if (syntax.where != null) this.visitCondition(syntax.where);
        syntax.triggers.forEach(node => this.visitReactionTrigger(node));
    }

    visitReactionIdentity(syntax: ReactionIdentitySyntax): void { this.visitNode(syntax); }

    visitReactionTrigger(syntax: ReactionTriggerSyntax): void {
        this.visitNode(syntax);
        this.visitTriggerSource(syntax.source);
        syntax.produces.forEach(node => this.visitProduces(node));
        syntax.invokes.forEach(node => this.visitInvokes(node));
    }

    visitProduces(syntax: ProducesSyntax): void {
        this.visitNode(syntax);
        if (syntax.stream != null) this.visitCommandStream(syntax.stream);
        if (syntax.when != null) this.visitCondition(syntax.when);
        if (syntax.inlineEvent !== null) this.visitEvent(syntax.inlineEvent);
        if (syntax.inlineOperation != null) this.visitOperation(syntax.inlineOperation);
        if (syntax.for !== null) this.visitExpression(syntax.for);
        syntax.mappings.forEach(node => this.visitPropertyMapping(node));
        syntax.tags.forEach(node => this.visitTag(node));
    }

    visitInvokes(syntax: InvokesSyntax): void {
        this.visitNode(syntax);
        syntax.mappings?.forEach(node => this.visitPropertyMapping(node));
        syntax.onRefused?.forEach(node => this.visitInvocationRefusal(node));
        syntax.branches?.forEach(node => this.visitInvocationBranch(node));
    }

    visitInvocationBranch(syntax: InvocationBranchSyntax): void {
        this.visitNode(syntax);
        syntax.produces.forEach(node => this.visitProduces(node));
    }

    visitInvocationRefusal(syntax: InvocationRefusalSyntax): void {
        this.visitNode(syntax);
        syntax.produces.forEach(node => this.visitProduces(node));
    }

    visitTriggerSource(syntax: TriggerSourceSyntax): void {
        this.visitNode(syntax);
    }

    // Explicit reference-only entry points. Default tree traversal remains the narrowed wire traversal;
    // dependency consumers opt into parser-owned side-table payloads rather than changing board visitors.
    visitTriggerData(syntax: TriggerDataSyntax): void {
        this.visitNode(syntax);
        if (syntax.type !== null) this.visitTypeRef(syntax.type);
    }
    visitConcurrency(syntax: ConcurrencySyntax): void { this.visitNode(syntax); }
    visitReducer(syntax: ReducerSyntax): void {
        this.visitNode(syntax);
        if (syntax.from != null) this.visitObserverFilter(syntax.from);
        syntax.rules.forEach(node => this.visitReducerRule(node));
    }
    visitReducerRule(syntax: ReducerRuleSyntax): void {
        this.visitNode(syntax);
        if (syntax.file !== null) this.visitFileReference(syntax.file);
        if (syntax.code !== null) this.visitCodeBlock(syntax.code);
    }
}
