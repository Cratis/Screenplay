// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { SpecificationGraphEdgeSyntax, SpecificationGraphElementSyntax, SpecificationGraphSyntax } from './Graphs';
import type { LifecycleSpecificationSyntax } from './Lifecycles';
import type { RecordSpecificationReturnSyntax, ScalarSpecificationReturnSyntax, SpecificationReturnSyntax } from './Responses';
import type { SpecificationRedeliverySyntax } from './SpecificationRedeliverySyntax';
import type {
    ScenarioStepSyntax, ScenarioSyntax, SpecificationAbilityAnswerSyntax, SpecificationCaptureSyntax, SpecificationClockSyntax, SpecificationCommandSyntax,
    SpecificationCompensatedSyntax, SpecificationErrorSyntax, SpecificationEventSyntax, SpecificationExampleSyntax,
    SpecificationGeneratedValueSyntax, SpecificationInvocationSyntax, SpecificationNoStreamSyntax, SpecificationNoTagsSyntax,
    SpecificationOperationFailureSyntax, SpecificationOperationSyntax, SpecificationQueryResultSyntax, SpecificationQuerySyntax,
    SpecificationReadModelSyntax, SpecificationStreamSyntax, SpecificationSyntax, SpecificationTimeZoneSyntax,
    SpecificationTriggerSyntax, SpecificationWhenQuerySyntax,
} from './Specifications';
import { ValueSyntaxWalker } from './ValueSyntaxWalker';

/** Walks specification fixtures, actions and assertions. */
export abstract class SpecificationSyntaxWalker extends ValueSyntaxWalker {
    visitScenario(syntax: ScenarioSyntax): void {
        this.visitNode(syntax);
        this.visitSpecification(syntax.given);
        syntax.steps.forEach(step => this.visitScenarioStep(step));
    }

    visitScenarioStep(syntax: ScenarioStepSyntax): void {
        this.visitNode(syntax);
        this.visitSpecification(syntax.body);
    }

    visitSpecification(syntax: SpecificationSyntax): void {
        this.visitNode(syntax);
        this.walkSpecificationSetup(syntax);
        this.walkSpecificationOperations(syntax);
        this.walkSpecificationGiven(syntax);
        this.walkSpecificationCommandAndFixtures(syntax);
        this.walkSpecificationAction(syntax);
        this.walkSpecificationAssertions(syntax);
        this.walkSpecificationOutcomes(syntax);
    }

    private walkSpecificationSetup(syntax: SpecificationSyntax): void {
        syntax.examples?.forEach(node => this.visitSpecificationExample(node));
        syntax.parameters?.forEach(node => { this.visitNode(node); this.visitTypeRef(node.type); });
        syntax.cases?.forEach(node => { this.visitNode(node); node.values.forEach(value => this.visitPropertyMapping(value)); });
        syntax.givenAbilityAnswers?.forEach(node => this.visitSpecificationAbilityAnswer(node));
        if (syntax.givenClock !== null) this.visitSpecificationClock(syntax.givenClock);
        if (syntax.givenTimeZone != null) this.visitSpecificationTimeZone(syntax.givenTimeZone);
    }

    private walkSpecificationOperations(syntax: SpecificationSyntax): void {
        syntax.givenOperationFailures?.forEach(node => this.visitSpecificationOperationFailure(node));
        syntax.thenOperations?.forEach(node => this.visitSpecificationOperation(node));
        syntax.thenCompensated?.forEach(node => this.visitSpecificationCompensated(node));
    }

    private walkSpecificationGiven(syntax: SpecificationSyntax): void {
        if (syntax.givenCallerPersona != null) this.visitNode(syntax.givenCallerPersona);
        if (syntax.givenIdentity != null) this.visitNode(syntax.givenIdentity);
        if (syntax.givenCaller != null) {
            this.visitNode(syntax.givenCaller);
            syntax.givenCaller.claims.forEach(node => this.visitNode(node));
        }
        syntax.given.forEach(node => this.visitSpecificationEvent(node));
        syntax.givenReadModels.forEach(node => this.visitSpecificationReadModel(node));
        syntax.givenGraphs?.forEach(node => this.visitSpecificationGraph(node));
    }

    private walkSpecificationCommandAndFixtures(syntax: SpecificationSyntax): void {
        if (syntax.when !== null) this.visitSpecificationCommand(syntax.when);
        syntax.givenCaptures.forEach(node => this.visitSpecificationCapture(node));
        syntax.givenGenerated?.forEach(node => this.visitSpecificationGeneratedValue(node));
    }

    private walkSpecificationAction(syntax: SpecificationSyntax): void {
        if (syntax.whenAppended !== null) this.visitSpecificationEvent(syntax.whenAppended);
        if (syntax.whenRedelivered != null) this.visitSpecificationRedelivery(syntax.whenRedelivered);
        if (syntax.whenClock !== null) this.visitSpecificationClock(syntax.whenClock);
        if (syntax.whenTrigger !== null) this.visitSpecificationTrigger(syntax.whenTrigger);
        if (syntax.whenCapture !== null) this.visitSpecificationCapture(syntax.whenCapture);
        if (syntax.whenQuery !== null) this.visitSpecificationWhenQuery(syntax.whenQuery);
    }

    private walkSpecificationAssertions(syntax: SpecificationSyntax): void {
        syntax.thenEvents.forEach(node => this.visitSpecificationEvent(node));
        syntax.thenReadModels.forEach(node => this.visitSpecificationReadModel(node));
        syntax.thenAbsentReadModels?.forEach(node => { this.visitNode(node); this.visitExpression(node.key); });
        syntax.thenGraphs?.forEach(node => this.visitSpecificationGraph(node));
        syntax.thenQueries?.forEach(node => this.walkSpecificationQuery(node));
        syntax.thenResults.forEach(node => this.visitSpecificationQueryResult(node));
        if (syntax.thenNoResult !== null) this.visitNode(syntax.thenNoResult);
    }

    private walkSpecificationOutcomes(syntax: SpecificationSyntax): void {
        if (syntax.thenDenied != null) this.visitNode(syntax.thenDenied);
        if (syntax.thenReturns != null) this.visitSpecificationReturn(syntax.thenReturns);
        syntax.thenErrors.forEach(node => this.walkSpecificationError(node));
        syntax.thenInvocations?.forEach(node => this.visitSpecificationInvocation(node));
    }

    private walkSpecificationQuery(syntax: SpecificationQuerySyntax): void {
        this.visitNode(syntax);
        syntax.arguments.forEach(value => this.visitPropertyMapping(value));
        syntax.results.forEach(result => this.visitSpecificationQueryResult(result));
    }

    private walkSpecificationError(syntax: SpecificationErrorSyntax): void {
        this.visitNode(syntax);
        if (syntax.caseValue != null) this.visitExpression(syntax.caseValue);
    }

    visitSpecificationInvocation(syntax: SpecificationInvocationSyntax): void {
        this.visitNode(syntax);
        syntax.values.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationRedelivery(syntax: SpecificationRedeliverySyntax): void {
        this.visitNode(syntax);
        if (syntax.for !== null) this.visitExpression(syntax.for);
        if (syntax.stream != null) this.visitSpecificationStream(syntax.stream);
        if (syntax.noStream != null) this.visitSpecificationNoStream(syntax.noStream);
        syntax.values.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationAbilityAnswer(syntax: SpecificationAbilityAnswerSyntax): void {
        this.visitNode(syntax);
        syntax.values.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationClock(syntax: SpecificationClockSyntax): void {
        this.visitNode(syntax);
    }

    visitSpecificationTimeZone(syntax: SpecificationTimeZoneSyntax): void { this.visitNode(syntax); }

    visitSpecificationTrigger(syntax: SpecificationTriggerSyntax): void {
        this.visitNode(syntax);
        syntax.values.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationGeneratedValue(syntax: SpecificationGeneratedValueSyntax): void {
        this.visitNode(syntax);
        this.visitExpression(syntax.source);
    }

    visitSpecificationCapture(syntax: SpecificationCaptureSyntax): void {
        this.visitNode(syntax);
        syntax.record.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationWhenQuery(syntax: SpecificationWhenQuerySyntax): void {
        this.visitNode(syntax);
        syntax.arguments.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationQueryResult(syntax: SpecificationQueryResultSyntax): void {
        this.visitNode(syntax);
        syntax.properties.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationExample(syntax: SpecificationExampleSyntax): void {
        this.visitNode(syntax);
        if (syntax.for !== null) this.visitExpression(syntax.for);
        if (syntax.stream != null) this.visitSpecificationStream(syntax.stream);
        if (syntax.noStream != null) this.visitSpecificationNoStream(syntax.noStream);
        syntax.values.forEach(node => this.visitPropertyMapping(node));
        syntax.generatedValues.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationEvent(syntax: SpecificationEventSyntax): void {
        this.visitNode(syntax);
        if (syntax.stream != null) this.visitSpecificationStream(syntax.stream);
        if (syntax.noStream != null) this.visitSpecificationNoStream(syntax.noStream);
        syntax.tags?.forEach(node => this.visitTag(node));
        if (syntax.noTags != null) this.visitSpecificationNoTags(syntax.noTags);
        syntax.values.forEach(node => this.visitPropertyMapping(node));
        if (syntax.for !== null) this.visitExpression(syntax.for);
    }

    visitSpecificationStream(syntax: SpecificationStreamSyntax): void {
        this.visitNode(syntax);
        if (syntax.streamId !== null) this.visitPropertyMapping(syntax.streamId);
        syntax.streamIdParts.forEach(part => this.visitPropertyMapping(part));
    }

    visitSpecificationNoStream(syntax: SpecificationNoStreamSyntax): void { this.visitNode(syntax); }

    visitSpecificationNoTags(syntax: SpecificationNoTagsSyntax): void { this.visitNode(syntax); }

    visitSpecificationCommand(syntax: SpecificationCommandSyntax): void {
        this.visitNode(syntax);
        (syntax.generatedValues ?? []).forEach(fixture => this.visitPropertyMapping(fixture));
        syntax.values.forEach(node => this.visitPropertyMapping(node));
        if (syntax.for !== null) this.visitExpression(syntax.for);
    }

    visitSpecificationReadModel(syntax: SpecificationReadModelSyntax): void {
        this.visitNode(syntax);
        syntax.properties.forEach(node => this.visitPropertyMapping(node));
    }

    visitSpecificationReturn(syntax: SpecificationReturnSyntax): void {
        if (syntax.kind === 'ScalarSpecificationReturnSyntax') this.visitScalarSpecificationReturn(syntax);
        else this.visitRecordSpecificationReturn(syntax);
    }

    visitScalarSpecificationReturn(syntax: ScalarSpecificationReturnSyntax): void {
        this.visitNode(syntax);
        this.visitExpression(syntax.value);
    }

    visitRecordSpecificationReturn(syntax: RecordSpecificationReturnSyntax): void {
        this.visitNode(syntax);
        syntax.fields.forEach(field => this.visitPropertyMapping(field));
    }

    visitSpecificationGraph(syntax: SpecificationGraphSyntax): void {
        this.visitNode(syntax);
        for (const element of syntax.elements) {
            this.visitSpecificationGraphElement(element);
        }
    }

    private visitSpecificationGraphElement(syntax: SpecificationGraphElementSyntax): void {
        this.visitNode(syntax);
        if (syntax.kind === 'SpecificationGraphNodeSyntax') {
            this.visitExpression(syntax.key);
        } else {
            this.visitSpecificationGraphEdgeEndpoints(syntax);
        }
        syntax.properties.forEach(node => this.visitPropertyMapping(node));
    }

    private visitSpecificationGraphEdgeEndpoints(syntax: SpecificationGraphEdgeSyntax): void {
        this.visitExpression(syntax.source);
        this.visitExpression(syntax.target);
        if (syntax.identity != null) this.visitExpression(syntax.identity);
    }

    visitLifecycleSpecification(syntax: LifecycleSpecificationSyntax): void {
        this.visitNode(syntax);
        syntax.given.forEach(node => this.visitSpecificationEvent(node));
        if (syntax.whenAppended !== null) this.visitSpecificationEvent(syntax.whenAppended);
        if (syntax.whenStarted !== null) this.visitExpression(syntax.whenStarted);
        syntax.outcomes.forEach(node => this.visitNode(node));
        syntax.then.forEach(node => this.visitNode(node));
    }

    visitSpecificationOperationFailure(syntax: SpecificationOperationFailureSyntax): void { this.visitNode(syntax); }
    visitSpecificationCompensated(syntax: SpecificationCompensatedSyntax): void { this.visitNode(syntax); }
    visitSpecificationOperation(syntax: SpecificationOperationSyntax): void {
        this.visitNode(syntax);
        syntax.values.forEach(value => this.visitPropertyMapping(value));
    }
}
