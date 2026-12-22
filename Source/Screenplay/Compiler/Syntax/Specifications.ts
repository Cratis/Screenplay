// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CaseValueExpressionSyntax, ExpressionSyntax, PropertyMappingSyntax } from './Expressions';
import { TagSyntax } from './Declarations';
import { SpecificationGraphSyntax } from './Graphs';
import { SpecificationParameterSyntax } from './SpecificationParameterSyntax';
import { SpecificationCaseSyntax } from './SpecificationCaseSyntax';
export type { SpecificationParameterSyntax } from './SpecificationParameterSyntax';
export type { SpecificationCaseSyntax } from './SpecificationCaseSyntax';
import { SpecificationDeniedSyntax, SpecificationReturnSyntax } from './Responses';
import { SyntaxNode } from './SyntaxNode';
import { SourceOptions } from './SourceOptions';
import { SpecificationOperationFailureSyntax } from './SpecificationOperationFailureSyntax';
import { SpecificationOperationSyntax } from './SpecificationOperationSyntax';
import { SpecificationCompensatedSyntax } from './SpecificationCompensatedSyntax';
import { SpecificationExampleSyntax } from './SpecificationExampleSyntax';
import { SpecificationRedeliverySyntax } from './SpecificationRedeliverySyntax';
import { SpecificationCallerPersonaSyntax } from './SpecificationCallerPersonaSyntax';
export type { SpecificationCallerPersonaSyntax } from './SpecificationCallerPersonaSyntax';
export type { SpecificationRedeliverySyntax } from './SpecificationRedeliverySyntax';

export type { SpecificationOperationFailureSyntax } from './SpecificationOperationFailureSyntax';
export type { SpecificationOperationSyntax } from './SpecificationOperationSyntax';
export type { SpecificationCompensatedSyntax } from './SpecificationCompensatedSyntax';
export type { SpecificationExampleSyntax } from './SpecificationExampleSyntax';

// 'given <System>.<Ability> returns|answers|fails': how an ability answers while a specification runs.
export interface SpecificationAbilityAnswerSyntax extends SyntaxNode {
    readonly kind: 'SpecificationAbilityAnswerSyntax';
    readonly ability: string;
    readonly answer: string;
    readonly outcome: string | null;
    readonly reason: string | null;
    readonly values: readonly PropertyMappingSyntax[];
}

// 'given <Event>', 'then <Event>' or 'when append <Event>', with the values it states.
export interface SpecificationEventSyntax extends SyntaxNode {
    readonly kind: 'SpecificationEventSyntax';
    readonly eventType: string;
    readonly inlineProperty?: string | null;
    readonly values: readonly PropertyMappingSyntax[];
    readonly for: ExpressionSyntax | null;
    readonly stream?: SpecificationStreamSyntax | null;
    readonly noStream?: SpecificationNoStreamSyntax | null;
    // Expected tags of a then event, in order and with duplicates; noTags asserts the event carries none.
    readonly tags?: readonly TagSyntax[];
    readonly noTags?: SpecificationNoTagsSyntax | null;
}

export interface SpecificationNoTagsSyntax extends SyntaxNode {
    readonly kind: 'SpecificationNoTagsSyntax';
}

export interface SpecificationStreamSyntax extends SyntaxNode {
    readonly kind: 'SpecificationStreamSyntax';
    readonly eventSource: string;
    readonly stream: string;
    readonly streamId: PropertyMappingSyntax | null;
    readonly streamIdParts: PropertyMappingSyntax[];
    readonly referenceLocation: SyntaxNode['location'];
    readonly referenceLength: number;
}

export interface SpecificationNoStreamSyntax extends SyntaxNode {
    readonly kind: 'SpecificationNoStreamSyntax';
}

// 'when <Command>', with the values it is executed with.
export interface SpecificationCommandSyntax extends SyntaxNode {
    readonly kind: 'SpecificationCommandSyntax';
    readonly commandType: string;
    readonly inlineProperty?: string | null;
    readonly generatedValues?: readonly PropertyMappingSyntax[];
    readonly values: readonly PropertyMappingSyntax[];
    readonly for: ExpressionSyntax | null;
}

// 'given readmodel <ReadModel>' or 'then readmodel <ReadModel> [exactly]'.
export interface SpecificationReadModelSyntax extends SyntaxNode {
    readonly kind: 'SpecificationReadModelSyntax';
    readonly inlineProperty?: string | null;
    readonly name: string;
    readonly properties: readonly PropertyMappingSyntax[];
    readonly exactly: boolean;
}

// 'then error' or 'then error "<reason>"'.
export interface SpecificationErrorSyntax extends SyntaxNode {
    readonly kind: 'SpecificationErrorSyntax';
    readonly caseValue?: CaseValueExpressionSyntax | null;
    readonly name: string | null;
}

// 'given generated <Command>.<property> = <value>' - the value the next invocation of the command by a reaction takes for a generated property.
export interface SpecificationGeneratedValueSyntax extends SyntaxNode {
    readonly kind: 'SpecificationGeneratedValueSyntax';
    readonly command: string;
    readonly property: string;
    readonly source: ExpressionSyntax;
}

// 'then invokes <Command>' - an invocation the specification's own slice's reactions are expected to make, with the values it passes.
export interface SpecificationInvocationSyntax extends SyntaxNode {
    readonly kind: 'SpecificationInvocationSyntax';
    readonly command: string;
    readonly values: readonly PropertyMappingSyntax[];
}

// 'given clock "<instant>"' or 'when clock "<instant>"' - an ISO 8601 instant as written.
export interface SpecificationClockSyntax extends SyntaxNode {
    readonly kind: 'SpecificationClockSyntax';
    readonly instant: string;
}

// 'given time zone "<id>"' - the zone the scenario runs in.
export interface SpecificationTimeZoneSyntax extends SyntaxNode {
    readonly kind: 'SpecificationTimeZoneSyntax';
    readonly id: string;
}

// 'when trigger <Trigger>', with the values the occurrence carries.
export interface SpecificationTriggerSyntax extends SyntaxNode {
    readonly kind: 'SpecificationTriggerSyntax';
    readonly trigger: string;
    readonly values: readonly PropertyMappingSyntax[];
}

// 'given capture <Capture>' or 'when capture <Capture>', with the fields of the source record.
export interface SpecificationCaptureSyntax extends SyntaxNode {
    readonly kind: 'SpecificationCaptureSyntax';
    readonly capture: string;
    readonly record: readonly PropertyMappingSyntax[];
}

// 'when query <Query>', with the arguments it is performed with.
export interface SpecificationWhenQuerySyntax extends SyntaxNode {
    readonly kind: 'SpecificationWhenQuerySyntax';
    readonly query: string;
    readonly arguments: readonly PropertyMappingSyntax[];
}

// 'then result [exactly]' - one result the query performed by 'when query' returns, in order.
export interface SpecificationQueryResultSyntax extends SyntaxNode {
    readonly kind: 'SpecificationQueryResultSyntax';
    readonly properties: readonly PropertyMappingSyntax[];
    readonly exactly: boolean;
}

// 'then no result' - the query performed by 'when query' returns nothing.
export interface SpecificationNoResultSyntax extends SyntaxNode {
    readonly kind: 'SpecificationNoResultSyntax';
}

export interface SpecificationAbsentReadModelSyntax extends SyntaxNode {
    readonly kind: 'SpecificationAbsentReadModelSyntax';
    readonly name: string;
    readonly key: ExpressionSyntax;
}

export interface SpecificationQuerySyntax extends SyntaxNode {
    readonly kind: 'SpecificationQuerySyntax';
    readonly query: string;
    readonly arguments: readonly PropertyMappingSyntax[];
    readonly results: readonly SpecificationQueryResultSyntax[];
    readonly exactly: boolean;
}

// 'given caller' - who the caller is: authenticated or not, the roles it holds and the claims it carries.
export interface SpecificationCallerSyntax extends SyntaxNode {
    readonly kind: 'SpecificationCallerSyntax';
    readonly authenticated: boolean;
    readonly roles: readonly string[];
    readonly claims: readonly SpecificationCallerClaimSyntax[];
    // The caller's identifier - 'id "alice"' - which $identity.id reads in a policy state condition.
    readonly id?: string;
    readonly userName?: string;
}

// One 'claim "<type>" = "<value>"' line of a caller.
export interface SpecificationIdentitySyntax extends SyntaxNode {
    readonly kind: 'SpecificationIdentitySyntax';
    readonly subject: string | null;
    readonly name: string | null;
    readonly userName: string | null;
}

export interface SpecificationCallerClaimSyntax extends SyntaxNode {
    readonly kind: 'SpecificationCallerClaimSyntax';
    readonly type: string;
    readonly value: string;
}

// An ordered sequence of steps across slices, declared in a feature.
export interface ScenarioSyntax extends SyntaxNode {
    readonly kind: 'ScenarioSyntax';
    readonly name: string;
    readonly description: string | null;
    readonly given: SpecificationSyntax;
    readonly steps: readonly ScenarioStepSyntax[];
}

export interface ScenarioStepSyntax extends SyntaxNode {
    readonly kind: 'ScenarioStepSyntax';
    readonly name: string;
    readonly body: SpecificationSyntax;
}

// A specification of a slice, and the shape a scenario holds its setup and step bodies in.
export interface SpecificationSyntax extends SyntaxNode {
    readonly kind: 'SpecificationSyntax';
    readonly parameters?: readonly SpecificationParameterSyntax[];
    readonly cases?: readonly SpecificationCaseSyntax[];
    readonly description?: string | null;
    readonly examples?: readonly SpecificationExampleSyntax[];
    readonly sourceOptions?: SourceOptions;
    readonly name: string;
    readonly thenAbsentReadModels?: readonly SpecificationAbsentReadModelSyntax[];
    readonly givenGraphs?: readonly SpecificationGraphSyntax[];
    readonly thenGraphs?: readonly SpecificationGraphSyntax[];
    readonly thenQueries?: readonly SpecificationQuerySyntax[];
    readonly given: readonly SpecificationEventSyntax[];
    readonly givenAbilityAnswers?: readonly SpecificationAbilityAnswerSyntax[];
    readonly givenCaller?: SpecificationCallerSyntax | null;
    readonly givenCallerPersona?: SpecificationCallerPersonaSyntax | null;
    readonly givenIdentity?: SpecificationIdentitySyntax | null;
    readonly givenReadModels: readonly SpecificationReadModelSyntax[];
    readonly when: SpecificationCommandSyntax | null;
    readonly whenAppended: SpecificationEventSyntax | null;
    readonly whenRedelivered?: SpecificationRedeliverySyntax | null;
    readonly thenEvents: readonly SpecificationEventSyntax[];
    readonly thenEventsInAnyOrder: boolean;
    readonly thenNoEvents?: boolean;
    readonly thenReadModels: readonly SpecificationReadModelSyntax[];
    readonly thenErrors: readonly SpecificationErrorSyntax[];
    readonly givenClock: SpecificationClockSyntax | null;
    readonly givenTimeZone?: SpecificationTimeZoneSyntax | null;
    readonly givenCaptures: readonly SpecificationCaptureSyntax[];
    readonly givenGenerated?: readonly SpecificationGeneratedValueSyntax[];
    readonly whenClock: SpecificationClockSyntax | null;
    readonly whenTrigger: SpecificationTriggerSyntax | null;
    readonly whenCapture: SpecificationCaptureSyntax | null;
    readonly whenQuery: SpecificationWhenQuerySyntax | null;
    readonly thenResults: readonly SpecificationQueryResultSyntax[];
    readonly thenNoResult: SpecificationNoResultSyntax | null;
    readonly thenDenied?: SpecificationDeniedSyntax | null;
    readonly thenReturns?: SpecificationReturnSyntax | null;
    readonly givenOperationFailures?: readonly SpecificationOperationFailureSyntax[];
    readonly thenOperations?: readonly SpecificationOperationSyntax[];
    readonly thenCompensated?: readonly SpecificationCompensatedSyntax[];
    readonly thenInvocations?: readonly SpecificationInvocationSyntax[];
}
