// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parseGivenIdentity } from './SpecificationIdentityParser';
import { parseRouteParts } from './EventSourceParser';
import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import { ExpressionSyntax, PropertyMappingSyntax } from '../Syntax/Expressions';
import {
    ScenarioStepSyntax, ScenarioSyntax, SpecificationAbilityAnswerSyntax, SpecificationCaptureSyntax, SpecificationClockSyntax, SpecificationTimeZoneSyntax, SpecificationGeneratedValueSyntax, SpecificationCommandSyntax, SpecificationErrorSyntax, SpecificationEventSyntax, SpecificationStreamSyntax, SpecificationNoStreamSyntax,
    SpecificationNoResultSyntax, SpecificationQueryResultSyntax, SpecificationReadModelSyntax, SpecificationSyntax, SpecificationTriggerSyntax,
    SpecificationNoTagsSyntax, SpecificationWhenQuerySyntax, SpecificationCallerPersonaSyntax, SpecificationOperationFailureSyntax, SpecificationOperationSyntax, SpecificationCompensatedSyntax, SpecificationRedeliverySyntax,
} from '../Syntax/Specifications';
import { SpecificationDeniedSyntax, SpecificationReturnSyntax } from '../Syntax/Responses';
import { dotNetWhitespace, nativePattern, pattern } from '../Text/patterns';
import { sourceStreamPattern } from '../Text/SourceStreamNames';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { containsCaseReference, parseCase, parseParameter, parseSpecificationValue as parseMappingSource, validateTable } from './SpecificationCaseParser';
import { parseDescription } from './DescriptionParser';
import { isFileDirective } from './FileReferences';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { addFixtureValue, addInlineValue } from './SpecificationExampleParser';
import { rejectOperationChildren } from './OperationParser';
import { generatedFixturePattern, generatedFixturePrefix, parseConcrete, parseConcreteMapping, parseReturn, thenReturnsPrefix } from './SpecificationResponseParser';
import { locationOf, SourceLine } from './SourceLine';
import { SourceLocation, sourceLocation } from '../Diagnostics/SourceLocation';
import { LifecycleExpectationKind, LifecycleExpectationSyntax, LifecycleOutcomeSyntax, LifecycleSpecificationSyntax } from '../Syntax/Lifecycles';
import { givenGraphPrefix, GraphStepHelpers, parseGraphStep, thenGraphPrefix } from './SpecificationGraphParser';
import { SpecificationGraphSyntax } from '../Syntax/Graphs';
import { SpecificationAbsentReadModelSyntax, SpecificationCallerClaimSyntax, SpecificationCallerSyntax, SpecificationIdentitySyntax, SpecificationInvocationSyntax, SpecificationQuerySyntax } from '../Syntax/Specifications';
import { TagSyntax } from '../Syntax/Declarations';
import { TagExpectationParser } from './TagExpectationParser';
import { parseStructuredValue, StructuredMarker, tryParseStructuredMapping } from './StructuredBlockParser';

const operationStepPrefix = pattern('^(?:given\\s+operation|then\\s+(?:operation|compensated))(?:\\s|$)');
const operationStep = pattern('^(given operation|then operation|then compensated)\\s+([A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)*)(\\s+fails)?$');
const header = pattern('^specification\\s+([A-Za-z_]\\w*)$');
const specificationHeader = header;
const scenarioHeader = pattern('^(?:scenario|step)\\s+([A-Za-z_]\\w*)$');
const scenarioCaller = pattern('^given\\s+caller\\b');
const callerPersonaPattern = pattern('^given caller as ([A-Za-z_]\\w*)$');
const stepName = '([A-Z]\\w*(?:\\.\\w+)*)';
const inlineAssignment = '(?:\\s+(?<property>[\\w.]+)\\s*=(?!=|>)\\s*(?<value>.+))?';
const stepPattern = (prefix: string, exactly = ''): RegExp => nativePattern(`^${prefix}\\s+${stepName}${exactly}${inlineAssignment}$`.replaceAll('\\s', dotNetWhitespace));
const givenPattern = stepPattern('given');
const whenAppendPattern = stepPattern('when\\s+append');
const whenPattern = stepPattern('when');
const thenEventPattern = stepPattern('then');
const thenQueryPrefix = pattern('^then\\s+query\\b');
const readModelPrefix = pattern('^(?:given|then)\\s+readmodel\\b');
const givenReadModelPattern = stepPattern('given\\s+readmodel');
const thenReadModelPattern = stepPattern('then\\s+readmodel', '(?<exactly>\\s+exactly)?');
const thenNoPrefix = pattern('^then\\s+no\\b');
const thenErrorPattern = pattern(`^then\\s+error\\s+"(${stringBodyPattern})"$`);
const mappingPattern = pattern('^([\\w.]+)\\s*=(?!=|>)\\s*(.+)$');
const nativeMappingPattern = nativePattern('^([\\w.]+)\\s*=(?!=|>)\\s*(.+)$');
const givenTimeZonePrefix = pattern('^given\\s+time\\s+zone\\b');
const givenTimeZonePattern = pattern(`^given\\s+time\\s+zone\\s+"(${stringBodyPattern})"$`);
const givenClockPrefix = pattern('^given\\s+clock\\b');
const givenCapturePrefix = pattern('^given\\s+capture\\b');
const thenInvokesPrefix = pattern('^then\\s+invokes\\b');
const thenInvokesPattern = pattern('^then\\s+invokes\\s+([A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)*)$');
const givenGeneratedPrefix = pattern('^given\\s+generated\\b');
const givenAbilityAnswerPrefix = pattern('^given\\s+[A-Za-z_]\\w*\\.[A-Za-z_]\\w*\\s+(?:returns|answers|fails)\\b');
const givenAbilityAnswerPattern = pattern(`^given\\s+([A-Za-z_]\\w*\\.[A-Za-z_]\\w*)\\s+(returns|answers|fails)(?:\\s+([A-Za-z_]\\w*)|\\s+"(${stringBodyPattern})")?$`);
const givenGeneratedPattern = pattern('^given\\s+generated\\s+([A-Z]\\w*)\\.([a-z_]\\w*)\\s*=(?!=|>)\\s*(.+)$');
const givenGeneratedBlockPattern = pattern('^given\\s+generated\\s+([A-Z]\\w*)\\.([a-z_]\\w*)(?:\\s+(none|empty))?$');
const whenClockPrefix = pattern('^when\\s+clock\\b');
const whenTriggerPrefix = pattern('^when\\s+trigger\\b');
const whenCapturePrefix = pattern('^when\\s+capture\\b');
const whenQueryPrefix = pattern('^when\\s+query\\b');
const thenResultPrefix = pattern('^then\\s+result\\b');
const noResultPrefix = pattern('^then\\s+no\\s+result\\b');
const whenRedeliveredPrefix = nativePattern('^when\\s+redelivered\\b');
const whenRedeliveredPattern = nativePattern('^when\\s+redelivered\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)\\s+to\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)$');
const noEventsPrefix = pattern('^then\\s+no\\s+events\\b');

// An instant in ISO 8601 - a date, a time to the minute or finer, and an explicit offset or Z - so the same text
// means the same moment wherever the specification runs.
const clockPattern = pattern('^(given|when)\\s+clock\\s+"(\\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}(?::\\d{2}(?:\\.\\d+)?)?(?:Z|[+-]\\d{2}:\\d{2}))"$');
const whenTriggerPattern = pattern('^when\\s+trigger\\s+([A-Za-z_]\\w*)$');
const capturePattern = pattern('^(?:given|when)\\s+capture\\s+([A-Za-z_]\\w*)$');
const whenQueryPattern = pattern('^when\\s+query\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)$');
const thenResultPattern = pattern('^then\\s+result(\\s+exactly)?$');
const thenAbsentReadModelPattern = nativePattern('^then\\s+no\\s+readmodel\\s+([A-Z]\\w*)\\s+for(?:\\s+(.+))?$');
const absentKeyStringPattern = nativePattern(`^(?:"${stringBodyPattern}"|'(?:[^'\\\\]|\\\\.)*')$`);
const thenQueryPattern = nativePattern('^then\\s+query\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)(\\s+exactly)?$');

interface SpecificationBody {
    given: SpecificationEventSyntax[];
    givenReadModels: SpecificationReadModelSyntax[];
    givenGraphs: SpecificationGraphSyntax[];
    thenGraphs: SpecificationGraphSyntax[];
    when: SpecificationCommandSyntax | null;
    whenAppended: SpecificationEventSyntax | null;
    whenRedelivered: SpecificationRedeliverySyntax | null;
    whenDeclared: boolean;
    thenEvents: SpecificationEventSyntax[];
    thenEventsInAnyOrder: boolean;
    thenNoEvents: boolean;
    noEventsLine?: SourceLine;
    thenReadModels: SpecificationReadModelSyntax[];
    thenErrors: SpecificationErrorSyntax[];
    thenAbsentReadModels: SpecificationAbsentReadModelSyntax[];
    thenQueries: SpecificationQuerySyntax[];
    givenClock: SpecificationClockSyntax | null;
    givenTimeZone: SpecificationTimeZoneSyntax | null;
    givenCaptures: SpecificationCaptureSyntax[];
    givenGenerated?: SpecificationGeneratedValueSyntax[];
    givenAbilityAnswers?: SpecificationAbilityAnswerSyntax[];
    whenClock: SpecificationClockSyntax | null;
    whenTrigger: SpecificationTriggerSyntax | null;
    whenCapture: SpecificationCaptureSyntax | null;
    whenQuery: SpecificationWhenQuerySyntax | null;
    thenResults: SpecificationQueryResultSyntax[];
    thenNoResult: SpecificationNoResultSyntax | null;
    thenDenied: SpecificationDeniedSyntax | null;
    givenCaller: SpecificationCallerSyntax | null;
    givenCallerPersona?: SpecificationCallerPersonaSyntax;
    givenIdentity?: SpecificationIdentitySyntax;
    thenReturns: SpecificationReturnSyntax | null;
    givenOperationFailures: SpecificationOperationFailureSyntax[];
    thenOperations: SpecificationOperationSyntax[];
    thenCompensated: SpecificationCompensatedSyntax[];
    thenInvocations?: SpecificationInvocationSyntax[];
}

interface SpecificationDetails {
    name: string;
    description: string | null;
    parameters: NonNullable<SpecificationSyntax['parameters']>[number][];
    cases: NonNullable<SpecificationSyntax['cases']>[number][];
}

export function parseSpecification(context: ParserContext, line: SourceLine): SpecificationSyntax {
    const name = header.exec(line.content)?.[1] ?? '';
    if (name === '') {
        context.error(DiagnosticCodes.InvalidSpecificationDeclaration, `Invalid specification declaration '${line.content}' - expected 'specification <Name>'`, locationOf(line));
    }
    const details: SpecificationDetails = { name, description: null, parameters: [], cases: [] };
    const body = parseSpecificationBody(context, line, details);
    validateNoEvents(context, body);
    validateQueryRejection(context, line, body);
    const { description, parameters, cases } = details;
    const { whenDeclared: _, noEventsLine: _noEventsLine, ...members } = body;
    const specification: SpecificationSyntax = { kind: 'SpecificationSyntax', sourceOptions: context.sourceOptions, name, description, ...members,
        ...(parameters.length === 0 ? {} : { parameters }), ...(cases.length === 0 ? {} : { cases }), location: locationOf(line) };
    validateTable(specification, context);
    return specification;
}

export function parseScenario(context: ParserContext, line: SourceLine): ScenarioSyntax {
    const name = scenarioName(context, line, 'scenario');
    const childCount = context.diagnostics.length;
    const given = newBody();
    const steps: ScenarioStepSyntax[] = [];
    const names = new Set<string>();
    let description: string | null = null;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const keyword = firstWord(child.content);
        if (keyword === 'description' && steps.length === 0) {
            description = parseDescription(context, child, description, `Scenario '${name}'`);
        } else if (keyword === 'given' && steps.length === 0 && isSharedScenarioGiven(child.content)) {
            parseGiven(context, child, given);
        } else if (keyword === 'step') {
            const step = parseScenarioStep(context, child);
            checkScenarioName(context, names, step.name, 'step', step.location);
            steps.push(step);
        } else {
            rejectScenarioLine(context, child, "Expected a scenario description, shared 'given' or 'step'.");
        }
    }
    if (steps.length === 0 && name !== '' && childCount === context.diagnostics.length) {
        context.error(DiagnosticCodes.ScenarioNeedsStep, 'A scenario requires at least one step.', locationOf(line));
    }
    return { kind: 'ScenarioSyntax', name, description, given: scenarioSpecification(context, line, name, given), steps, location: locationOf(line) };
}

function parseScenarioStep(context: ParserContext, line: SourceLine): ScenarioStepSyntax {
    const name = scenarioName(context, line, 'step');
    const diagnosticCount = context.diagnostics.length;
    const body = newBody();
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        parseScenarioStepLine(context, child, body, name);
    }
    if (!body.whenDeclared && name !== '' && diagnosticCount === context.diagnostics.length) {
        context.error(DiagnosticCodes.ScenarioStepNeedsOneAction, "A scenario step requires exactly one 'when' action.", locationOf(line));
    }
    validateNoEvents(context, body);
    validateQueryRejection(context, line, body);
    return { kind: 'ScenarioStepSyntax', name, body: scenarioSpecification(context, line, name, body), location: locationOf(line) };
}

function parseScenarioStepLine(context: ParserContext, line: SourceLine, body: SpecificationBody, name: string): void {
    const keyword = firstWord(line.content);
    if (keyword === 'given' && !body.whenDeclared && scenarioCaller.test(line.content)) return parseGiven(context, line, body);
    if (keyword === 'when' && !whenRedeliveredPrefix.test(line.content)) {
        if (!body.whenDeclared) return parseWhen(context, line, body, name);
        context.error(DiagnosticCodes.ScenarioStepNeedsOneAction, "A scenario step requires exactly one 'when' action.", locationOf(line));
        context.skipBlock(line.indent);
        return;
    }
    if (keyword === 'then' && body.whenDeclared) {
        if (!parseOperationStep(context, line, body)) parseThen(context, line, body);
        return;
    }
    rejectScenarioLine(context, line, "Expected an optional 'given caller', one 'when' action and then checkpoints in a scenario step.");
}

function isSharedScenarioGiven(content: string): boolean {
    return [scenarioCaller, givenClockPrefix, givenCapturePrefix, readModelPrefix, givenPattern].some(rule => rule.test(content));
}

function scenarioSpecification(context: ParserContext, line: SourceLine, name: string, body: SpecificationBody): SpecificationSyntax {
    const { whenDeclared: _, noEventsLine: _noEventsLine, ...members } = body;
    return { kind: 'SpecificationSyntax', sourceOptions: context.sourceOptions, name, description: null, ...members, location: locationOf(line) };
}

function scenarioName(context: ParserContext, line: SourceLine, kind: 'scenario' | 'step'): string {
    const name = scenarioHeader.exec(line.content)?.[1] ?? '';
    if (name === '') context.error(DiagnosticCodes.InvalidScenarioDeclaration, `Expected '${kind} <Name>'.`, locationOf(line));
    return name;
}

export function checkScenarioName(context: Pick<ParserContext, 'error'>, names: Set<string>, name: string, kind: 'scenario' | 'step', location: SourceLocation): void {
    if (name === '') return;
    if (names.has(name)) context.error(DiagnosticCodes.DuplicateScenarioName, `A ${kind} named '${name}' is already declared here.`, location);
    names.add(name);
}

export function rejectMisplacedScenario(context: ParserContext, line: SourceLine): boolean {
    const keyword = firstWord(line.content);
    if (keyword === 'scenario') rejectScenarioLine(context, line, 'A scenario belongs in a feature.');
    else if (keyword === 'step') rejectScenarioLine(context, line, 'A step belongs in a scenario.');
    else return false;
    return true;
}

function rejectScenarioLine(context: ParserContext, line: SourceLine, message: string): void {
    context.error(DiagnosticCodes.InvalidScenarioDeclaration, message, locationOf(line));
    context.skipBlock(line.indent);
}

function newBody(): SpecificationBody {
    return {
        givenOperationFailures: [], thenOperations: [], thenCompensated: [], thenAbsentReadModels: [], thenQueries: [],
        given: [], givenReadModels: [], givenGraphs: [], thenGraphs: [], when: null, whenAppended: null, whenRedelivered: null, whenDeclared: false,
        thenEvents: [], thenEventsInAnyOrder: false, thenNoEvents: false, thenReadModels: [], thenErrors: [],
        givenClock: null, givenTimeZone: null, givenCaptures: [], whenClock: null, whenTrigger: null, whenCapture: null, whenQuery: null, thenResults: [], thenNoResult: null, thenDenied: null, givenCaller: null, thenReturns: null,
    };
}

function parseSpecificationBody(context: ParserContext, line: SourceLine, details: SpecificationDetails): SpecificationBody {
    const body = newBody();
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (isFileDirective(child) || parseOperationStep(context, child, body)) continue;
        parseSpecificationDirective(context, child, body, details);
    }
    return body;
}

function parseSpecificationDirective(context: ParserContext, line: SourceLine, body: SpecificationBody, details: SpecificationDetails): void {
    // Absence assertions admit any whitespace after 'then'; every other directive keeps its first word.
    const keyword = thenNoPrefix.test(line.content) ? 'then' : firstWord(line.content);
    if (keyword === 'parameter' || keyword === 'case') return parseTableDirective(context, line, details, keyword);
    if (keyword === 'description') {
        details.description = parseDescription(context, line, details.description, `Specification '${details.name}'`);
        return;
    }
    if (keyword === 'given') return parseGiven(context, line, body);
    if (keyword === 'when') return parseWhen(context, line, body, details.name);
    if (keyword === 'then') return parseThen(context, line, body);
    const expected = ['description', 'file', 'parameter', 'case', 'given', 'when', 'then'];
    context.error(DiagnosticCodes.UnknownSpecificationDirective, `Unexpected '${keyword}' in specification body - expected ${expected.join(', ')}${nameSuggestionSuffix(keyword, expected)}`, locationOf(line));
    context.skipBlock(line.indent);
}

function parseTableDirective(context: ParserContext, line: SourceLine, details: SpecificationDetails, keyword: 'parameter' | 'case'): void {
    if (keyword === 'parameter') {
        const parameter = parseParameter(context, line);
        if (parameter !== null) details.parameters.push(parameter);
        return;
    }
    const row = parseCase(context, line);
    if (row !== null) details.cases.push(row);
}

function validateNoEvents(context: ParserContext, body: SpecificationBody): void {
    if (body.noEventsLine === undefined || !hasOutcomeConflictingWithNoEvents(body)) return;
    context.error(DiagnosticCodes.InvalidNoEventsExpectation,
        "'then no events' cannot accompany event, event-order, error or denial expectations.", locationOf(body.noEventsLine));
}

function hasOutcomeConflictingWithNoEvents(body: SpecificationBody): boolean {
    return body.thenEvents.length > 0 || body.thenEventsInAnyOrder || body.thenErrors.length > 0 || body.thenDenied !== null;
}

function validateQueryRejection(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    if (!isQueryRejectionCandidate(body) || isWellFormedQueryRejection(body)) return;
    context.error(DiagnosticCodes.MismatchedSpecificationQueryResult,
        "A query rejection requires exactly one query and one 'then error', no action, and no other outcomes", locationOf(line));
}

function isQueryRejectionCandidate(body: SpecificationBody): boolean {
    return body.thenErrors.length > 0 && queriedCallCount(body) > 0 && (body.whenQuery !== null || !hasAction(body));
}

function isWellFormedQueryRejection(body: SpecificationBody): boolean {
    return !hasAction(body) && hasOneQueryAndOneError(body) && !hasOtherOutcome(body);
}

function hasOneQueryAndOneError(body: SpecificationBody): boolean {
    return queriedCallCount(body) === 1 && body.thenErrors.length === 1;
}

function hasAction(body: SpecificationBody): boolean {
    return [body.when, body.whenAppended, body.whenClock, body.whenTrigger, body.whenCapture, body.whenRedelivered].some(action => action !== null);
}

function queriedCallCount(body: SpecificationBody): number {
    return body.thenQueries.length + (body.whenQuery === null ? 0 : 1);
}

function hasOtherOutcome(body: SpecificationBody): boolean {
    return [
        body.thenResults.length > 0,
        body.thenNoResult !== null,
        body.thenDenied !== null,
        body.thenEvents.length > 0,
        body.thenNoEvents,
        body.thenEventsInAnyOrder,
        body.thenReadModels.length > 0,
        body.thenAbsentReadModels.length > 0,
        body.thenReturns !== null,
        body.thenQueries.some(query => query.results.length > 0)
    ].some(outcome => outcome);
}

function parseOperationStep(context: ParserContext, line: SourceLine, body: SpecificationBody): boolean {
    if (!operationStepPrefix.test(line.content)) return false;
    const match = operationStep.exec(line.content);
    if (match === null || (match[1] === 'given operation') !== (match[3] !== undefined)) {
        context.error(DiagnosticCodes.InvalidOperationSpecification, "Expected 'given operation <Name> fails', 'then operation <Name>' or 'then compensated <Name>'.", locationOf(line));
        skipBody(context, line.indent);
    } else if (match[1] === 'then operation') {
        body.thenOperations.push(parseOperationExpectation(context, line, match[2]));
    } else {
        rejectOperationChildren(context, line, DiagnosticCodes.InvalidOperationSpecification, 'Failure and compensation assertions cannot have children.');
        if (match[1] === 'given operation') body.givenOperationFailures.push({ kind: 'SpecificationOperationFailureSyntax', operation: match[2], location: locationOf(line) });
        else body.thenCompensated.push({ kind: 'SpecificationCompensatedSyntax', operation: match[2], location: locationOf(line) });
    }
    return true;
}

function parseOperationExpectation(context: ParserContext, line: SourceLine, operation: string): SpecificationOperationSyntax {
    const values: PropertyMappingSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const value = parseConcreteMapping(context, child, mappingPattern, DiagnosticCodes.InvalidOperationSpecification);
        if (value !== null) values.push(value);
    }
    return { kind: 'SpecificationOperationSyntax', operation, values, location: locationOf(line) };
}

// The Given state the rules read and write: a narrow view of the specification body, so null versus undefined and lazy initialization stay the body's own.
type GivenState = Pick<SpecificationBody, 'given' | 'givenReadModels' | 'givenGraphs' | 'givenClock' | 'givenTimeZone' | 'givenCaptures' | 'givenGenerated' | 'givenAbilityAnswers' | 'givenCaller' | 'givenCallerPersona' | 'givenIdentity'>;

interface GivenRule {
    readonly matches: (line: SourceLine) => boolean;
    readonly parse: (context: ParserContext, line: SourceLine, state: GivenState) => void;
}

// Tried in order; the first match handles the line. The event rule matches everything, so a malformed Given keeps the event parser's diagnostics and recovery.
const givenIdentityPrefix = pattern(`^given${dotNetWhitespace}+identity\\b`);
const givenRules: readonly GivenRule[] = [
    { matches: line => givenClockPrefix.test(line.content), parse: parseGivenClock },
    { matches: line => givenTimeZonePrefix.test(line.content), parse: parseGivenTimeZone },
    { matches: line => givenGeneratedPrefix.test(line.content), parse: parseGivenGeneratedValue },
    { matches: line => givenAbilityAnswerPrefix.test(line.content), parse: parseGivenAbilityAnswer },
    { matches: line => givenCapturePrefix.test(line.content), parse: parseGivenCapture },
    { matches: line => line.content.startsWith('given caller'), parse: parseGivenCaller },
    { matches: line => givenIdentityPrefix.test(line.nativeContent ?? line.content), parse: (context, line, state) => {
        state.givenIdentity = parseGivenIdentity(context, line, state.givenIdentity);
    } },
    { matches: line => givenGraphPrefix.test(line.content), parse: parseGivenGraph },
    { matches: line => readModelPrefix.test(line.content), parse: parseGivenReadModel },
    { matches: () => true, parse: parseGivenEvent },
];

function parseGiven(context: ParserContext, line: SourceLine, state: GivenState): void {
    for (const rule of givenRules) {
        if (rule.matches(line)) {
            rule.parse(context, line, state);
            return;
        }
    }
}

function parseGivenClock(context: ParserContext, line: SourceLine, state: GivenState): void {
    if (state.givenClock !== null) {
        context.error(DiagnosticCodes.InvalidSpecificationClock, 'A specification states its clock at most once.', locationOf(line));
        skipBody(context, line.indent);
    } else {
        state.givenClock = parseClock(context, line, 'given');
    }
}

function parseGivenTimeZone(context: ParserContext, line: SourceLine, state: GivenState): void {
    const match = givenTimeZonePattern.exec(line.content);
    skipBody(context, line.indent);
    if (state.givenTimeZone !== null || match === null) {
        context.error(DiagnosticCodes.InvalidSpecificationTimeZone, "A specification states its time zone at most once, as 'given time zone \"<id>\"'.", locationOf(line));
    } else {
        state.givenTimeZone = { kind: 'SpecificationTimeZoneSyntax', id: unescapeString(match[1]), location: locationOf(line) };
    }
}

function parseGivenGeneratedValue(context: ParserContext, line: SourceLine, state: GivenState): void {
    const pinned = parseGivenGenerated(context, line);
    if (pinned !== null) {
        (state.givenGenerated ??= []).push(pinned);
    }
}

function parseGivenAbilityAnswer(context: ParserContext, line: SourceLine, state: GivenState): void {
    const match = givenAbilityAnswerPattern.exec(line.content);
    if (match === null || !isAbilityAnswerForm(match)) {
        context.error(DiagnosticCodes.InvalidSpecificationInvocation, `Invalid ability answer '${line.content}' - expected 'given <System>.<Ability> returns', 'answers <Outcome>' or 'fails ["reason"]'`, locationOf(line));
        skipBody(context, line.indent);
        return;
    }
    const answerKind = match[2];
    const values = answerKind === 'returns' ? parseValues(context, line) : [];
    if (answerKind !== 'returns') skipBody(context, line.indent);
    (state.givenAbilityAnswers ??= []).push({
        kind: 'SpecificationAbilityAnswerSyntax',
        ability: match[1],
        answer: answerKind,
        outcome: match[3] ?? null,
        reason: match[4] !== undefined ? unescapeString(match[4]) : null,
        values,
        location: locationOf(line),
    });
}

function isAbilityAnswerForm(match: RegExpExecArray): boolean {
    const [, , answer, outcome, reason] = match;
    if (answer === 'returns') return outcome === undefined && reason === undefined;
    if (answer === 'answers') return outcome !== undefined;
    return outcome === undefined;
}

function parseGivenCapture(context: ParserContext, line: SourceLine, state: GivenState): void {
    const capture = parseCapture(context, line, 'given');
    if (capture !== null) {
        state.givenCaptures.push(capture);
    }
}

function parseGivenCaller(context: ParserContext, line: SourceLine, state: GivenState): void {
    if (state.givenCaller !== null || state.givenCallerPersona !== undefined) {
        context.error(DiagnosticCodes.DuplicateSpecificationCallerOrDenied, "A specification has at most one 'given caller' block.", locationOf(line));
        context.skipBlock(line.indent);
    } else if (line.content.startsWith('given caller as')) {
        parseGivenCallerPersona(context, line, state);
    } else {
        state.givenCaller = parseCaller(context, line);
    }
}

function parseGivenCallerPersona(context: ParserContext, line: SourceLine, state: GivenState): void {
    const match = callerPersonaPattern.exec(line.content);
    if (match === null) context.error(DiagnosticCodes.InvalidSpecificationCallerPersona, "Expected 'given caller as <Persona>'.", locationOf(line));
    const child = context.peekChild(line.indent);
    if (child !== undefined) context.error(DiagnosticCodes.InvalidSpecificationCallerPersona, "'given caller as <Persona>' has no body; use an explicit 'given caller' for refinements.", locationOf(child));
    skipBody(context, line.indent);
    if (match !== null) state.givenCallerPersona = { kind: 'SpecificationCallerPersonaSyntax', name: match[1], location: locationOf(line) };
}

function parseGivenGraph(context: ParserContext, line: SourceLine, state: GivenState): void {
    const graph = parseGraphStep(context, line, 'given', graphHelpers);
    if (graph !== undefined) state.givenGraphs.push(graph);
}

const graphHelpers: GraphStepHelpers = { parseValues: (context, parent) => parseValues(context, parent), skipBody };

function parseGivenReadModel(context: ParserContext, line: SourceLine, state: GivenState): void {
    const readModel = parseReadModelStep(context, line, givenReadModelPattern, 'given');
    if (readModel !== undefined) {
        state.givenReadModels.push(readModel);
    }
}

function parseGivenEvent(context: ParserContext, line: SourceLine, state: GivenState): void {
    const event = parseEventStep(context, line, givenPattern, 'given');
    if (event !== undefined) {
        state.given.push(event);
    }
}

const callerIdPattern = pattern(`^id${dotNetWhitespace}+"(${stringBodyPattern})"$`);
const callerUserNamePattern = pattern(`^userName${dotNetWhitespace}+"(${stringBodyPattern})"$`);
const callerRolePattern = pattern(`^role${dotNetWhitespace}+"(${stringBodyPattern})"$`);
const callerClaimPattern = pattern(`^claim${dotNetWhitespace}+"(${stringBodyPattern})"${dotNetWhitespace}*=${dotNetWhitespace}*"(${stringBodyPattern})"$`);

interface CallerFixture {
    authenticated: boolean;
    id?: string;
    userName?: string;
    roles: string[];
    claims: SpecificationCallerClaimSyntax[];
}

// 'given caller' and the authenticated, role and claim lines under it.
function parseCaller(context: ParserContext, line: SourceLine): SpecificationCallerSyntax | null {
    if (line.content !== 'given caller') {
        context.error(DiagnosticCodes.InvalidSpecificationCaller, "Expected exactly 'given caller'.", locationOf(line));
        context.skipBlock(line.indent);
        return null;
    }
    const fixture: CallerFixture = { authenticated: false, roles: [], claims: [] };
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        parseCallerFixture(context, child, fixture);
    }
    const { authenticated, id, userName, roles, claims } = fixture;
    return { kind: 'SpecificationCallerSyntax', authenticated, roles, claims, ...(id === undefined ? {} : { id }), ...(userName === undefined ? {} : { userName }), location: locationOf(line) };
}

function parseCallerFixture(context: ParserContext, line: SourceLine, fixture: CallerFixture): void {
    const role = callerRolePattern.exec(line.content);
    const claim = callerClaimPattern.exec(line.content);
    const identifier = callerIdPattern.exec(line.content);
    const userName = callerUserNamePattern.exec(line.content);
    if (line.content === 'authenticated' && !fixture.authenticated) {
        fixture.authenticated = true;
    } else if (identifier !== null && fixture.id === undefined) {
        fixture.id = unescapeString(identifier[1]);
    } else if (userName !== null && fixture.userName === undefined) {
        fixture.userName = unescapeString(userName[1]);
    } else if (role !== null) {
        fixture.roles.push(unescapeString(role[1]));
    } else if (claim !== null) {
        fixture.claims.push({ kind: 'SpecificationCallerClaimSyntax', type: unescapeString(claim[1]), value: unescapeString(claim[2]), location: locationOf(line) });
    } else {
        context.error(containsCaseReference(line.content) ? DiagnosticCodes.InvalidSpecificationCaseReference : DiagnosticCodes.InvalidSpecificationCaller, `Invalid caller fixture '${line.content}' - expected authenticated, role "...", or claim "..." = "...".`, locationOf(line));
    }
}

function parseWhen(context: ParserContext, line: SourceLine, body: SpecificationBody, name: string): void {
    const appends = line.content.startsWith('when append');
    if (body.whenDeclared) {
        rejectDuplicateWhen(context, line, name, body.whenAppended !== null || appends);
        return;
    }
    body.whenDeclared = true;
    parseWhenAction(context, line, body, appends);
}

function rejectDuplicateWhen(context: ParserContext, line: SourceLine, name: string, conflicts: boolean): void {
    const code = conflicts ? DiagnosticCodes.ConflictingSpecificationActions : DiagnosticCodes.DuplicateSpecificationWhen;
    context.error(code, `Specification '${name}' already declares a 'when' - a specification can have at most one`, locationOf(line));
    skipBody(context, line.indent);
}

function parseWhenAction(context: ParserContext, line: SourceLine, body: SpecificationBody, appends: boolean): void {
    if (appends) {
        body.whenAppended = parseEventStep(context, line, whenAppendPattern, 'when append') ?? null;
        return;
    }
    if (whenRedeliveredPrefix.test(line.content)) {
        body.whenRedelivered = parseRedelivery(context, line);
        return;
    }
    if (whenClockPrefix.test(line.content)) {
        body.whenClock = parseClock(context, line, 'when');
        return;
    }
    if (whenTriggerPrefix.test(line.content)) {
        body.whenTrigger = parseNamedStep(context, line, {
            regex: whenTriggerPattern, code: DiagnosticCodes.InvalidSpecificationTrigger, keyword: 'when trigger', expected: 'when trigger <Trigger>',
        }, (trigger, values) => ({ kind: 'SpecificationTriggerSyntax', trigger, values, location: locationOf(line) }));
        return;
    }
    if (whenCapturePrefix.test(line.content)) {
        body.whenCapture = parseCapture(context, line, 'when');
        return;
    }
    if (whenQueryPrefix.test(line.content)) {
        body.whenQuery = parseNamedStep(context, line, {
            regex: whenQueryPattern, code: DiagnosticCodes.InvalidSpecificationQueryAction, keyword: 'when query', expected: 'when query <Query>', queryArguments: true,
        }, (query, values) => ({ kind: 'SpecificationWhenQuerySyntax', query, arguments: values, location: locationOf(line) }));
        return;
    }
    body.when = parseWhenCommand(context, line);
}

function parseRedelivery(context: ParserContext, line: SourceLine): SpecificationRedeliverySyntax | null {
    const match = whenRedeliveredPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.UnmatchedRedeliveredOccurrence, "Expected 'when redelivered <Event> to <Reaction>'.", locationOf(line));
        skipBody(context, line.indent);
        return null;
    }
    return { kind: 'SpecificationRedeliverySyntax', eventType: match[1], reaction: match[2], ...parseValuesWithEventSource(context, line, { eventKeyword: 'when redelivered' }), location: locationOf(line) };
}

function parseWhenCommand(context: ParserContext, line: SourceLine): SpecificationCommandSyntax | null {
    const match = whenPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidSpecificationWhen, `Invalid 'when' declaration '${line.content}' - expected 'when <CommandType>' or 'when append <EventType>'`, locationOf(line));
        skipBody(context, line.indent);
        return null;
    }
    const generatedValues: PropertyMappingSyntax[] = [];
    const values = parseValuesWithEventSource(context, line, { generated: generatedValues, inline: match });
    return { kind: 'SpecificationCommandSyntax', commandType: match[1], ...values, generatedValues, inlineProperty: match.groups?.property ?? null, location: locationOf(line) };
}

type ThenRule = (context: ParserContext, line: SourceLine, body: SpecificationBody) => boolean;

function thenRule(matches: (line: SourceLine) => boolean, parse: (context: ParserContext, line: SourceLine, body: SpecificationBody) => void): ThenRule {
    return (context, line, body) => {
        if (!matches(line)) return false;
        parse(context, line, body);
        return true;
    };
}

// Stop at the first matching directive, even if its body is invalid. Unmatched lines are event assertions.
const thenRules: readonly ThenRule[] = [
    thenRule(line => noEventsPrefix.test(line.content), parseThenNoEvents),
    thenRule(line => thenReturnsPrefix.test(line.content), parseThenReturn),
    thenRule(line => line.content.startsWith('then events'), parseThenEventOrder),
    thenRule(line => thenResultPrefix.test(line.content), parseResult),
    thenRule(line => noResultPrefix.test(line.content), parseThenNoResult),
    thenRule(line => thenInvokesPrefix.test(line.content), parseThenInvocation),
    thenRule(line => line.content.startsWith('then denied'), parseThenDenied),
    tryParseThenError,
    thenRule(line => thenNoPrefix.test(line.content), parseThenAbsenceDirective),
    thenRule(line => thenGraphPrefix.test(line.content), parseThenGraph),
    thenRule(line => thenQueryPrefix.test(line.content), parseThenQueryDirective),
    thenRule(line => readModelPrefix.test(line.content), parseThenReadModel),
];

function parseThen(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    for (const rule of thenRules) {
        if (rule(context, line, body)) return;
    }
    const event = parseEventStep(context, line, thenEventPattern, 'then');
    if (event !== undefined) body.thenEvents.push(event);
}

function parseThenNoEvents(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    if (line.content !== 'then no events' || body.thenNoEvents) {
        context.error(DiagnosticCodes.InvalidNoEventsExpectation, "Expected one 'then no events' directive.", locationOf(line));
    } else {
        body.thenNoEvents = true;
        body.noEventsLine = line;
    }
    const child = context.peekChild(line.indent);
    if (child !== undefined) context.error(DiagnosticCodes.InvalidNoEventsExpectation, "'then no events' cannot have child mappings.", locationOf(child));
    skipBody(context, line.indent);
}

function parseThenReturn(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    const expectation = parseReturn(context, line);
    if (body.thenReturns !== null) {
        context.error(DiagnosticCodes.InvalidReturnExpectation, 'A specification declares at most one return expectation.', locationOf(line));
    } else {
        body.thenReturns = expectation;
    }
}

function parseThenEventOrder(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    if (line.content !== 'then events in any order' || body.thenEventsInAnyOrder) {
        context.error(DiagnosticCodes.InvalidSpecificationEventOrder, 'Expected one \'then events in any order\' directive.', locationOf(line));
    } else {
        body.thenEventsInAnyOrder = true;
    }
    skipBody(context, line.indent);
}

function parseThenNoResult(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    if (line.content !== 'then no result' || body.thenNoResult !== null) {
        context.error(DiagnosticCodes.InvalidSpecificationQueryAction, 'Expected one \'then no result\' directive.', locationOf(line));
    } else {
        body.thenNoResult = { kind: 'SpecificationNoResultSyntax', location: locationOf(line) };
    }
    skipBody(context, line.indent);
}

function parseThenInvocation(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    const invocation = parseNamedStep(context, line, {
        regex: thenInvokesPattern, code: DiagnosticCodes.InvalidSpecificationInvocation, keyword: 'then invokes', expected: 'then invokes <Command>',
    }, (command, values): SpecificationInvocationSyntax => ({ kind: 'SpecificationInvocationSyntax', command, values, location: locationOf(line) }));
    if (invocation !== null) (body.thenInvocations ??= []).push(invocation);
}

function parseThenDenied(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    if (line.content !== 'then denied') {
        context.error(DiagnosticCodes.InvalidSpecificationDenied, 'Expected exactly \'then denied\'.', locationOf(line));
        skipBody(context, line.indent);
    } else if (body.thenDenied !== null) {
        context.error(DiagnosticCodes.DuplicateSpecificationCallerOrDenied, "A specification has at most one 'then denied' outcome.", locationOf(line));
    } else {
        body.thenDenied = { kind: 'SpecificationDeniedSyntax', location: locationOf(line) };
    }
}

function tryParseThenError(context: ParserContext, line: SourceLine, body: SpecificationBody): boolean {
    if (line.content === 'then error') {
        body.thenErrors.push({ kind: 'SpecificationErrorSyntax', name: null, location: locationOf(line) });
        return true;
    }
    if (line.content.startsWith('then error case.')) {
        const caseValue = parseMappingSource(line.content.substring(11), { ...locationOf(line), column: locationOf(line).column + 11 }, context);
        if (caseValue.kind === 'CaseValueExpressionSyntax') body.thenErrors.push({ kind: 'SpecificationErrorSyntax', name: null, caseValue, location: locationOf(line) });
        return true;
    }
    const error = thenErrorPattern.exec(line.content);
    if (error !== null) {
        body.thenErrors.push({ kind: 'SpecificationErrorSyntax', name: unescapeString(error[1]), location: locationOf(line) });
        return true;
    }
    if (firstWord(line.content.substring('then'.length).trim()) !== 'error') return false;
    context.error(DiagnosticCodes.InvalidThenError, `Invalid 'then error' declaration '${line.content}' - expected 'then error' or 'then error "<reason>"'`, locationOf(line));
    skipBody(context, line.indent);
    return true;
}

function parseThenAbsenceDirective(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    const absent = parseThenAbsence(context, line);
    if (absent !== null) body.thenAbsentReadModels.push(absent);
}

function parseThenGraph(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    const graph = parseGraphStep(context, line, 'then', graphHelpers);
    if (graph !== undefined) body.thenGraphs.push(graph);
}

function parseThenQueryDirective(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    const query = parseThenQuery(context, line);
    if (query !== null) body.thenQueries.push(query);
}

function parseThenReadModel(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    const readModel = parseReadModelStep(context, line, thenReadModelPattern, 'then');
    if (readModel !== undefined) body.thenReadModels.push(readModel);
}

function parseThenAbsence(context: ParserContext, line: SourceLine): SpecificationAbsentReadModelSyntax | null {
    // Legacy documents keep skipping these assertions silently; Exact mirrors the native diagnostics.
    if (context.sourceOptions.numericMode === 'exact') return parseAbsentReadModel(context, line);
    const match = thenAbsentReadModelPattern.exec(line.content);
    if (match !== null && opensAbsenceKeyBlock(context, line, match)) {
        return { kind: 'SpecificationAbsentReadModelSyntax', name: match[1], key: parseStructuredValue(context.valueContext, line, undefined), location: locationOf(line) };
    }
    const absence = parseLegacyAbsenceKey(context, line, match);
    context.skipOpaqueBlock(line.indent);
    return absence;
}

function parseLegacyAbsenceKey(context: ParserContext, line: SourceLine, match: RegExpExecArray | null): SpecificationAbsentReadModelSyntax | null {
    if (match === null || !hasInlineAbsenceKey(match[2])) return null;
    const key = parseMappingSource(match[2].trim(), locationOf(line), context.valueContext);
    return isConcreteAbsenceKey(key) ? { kind: 'SpecificationAbsentReadModelSyntax', name: match[1], key, location: locationOf(line) } : null;
}

// The Exact port of C# ParseAbsentReadModel: every malformed part is reported rather than dropped.
function parseAbsentReadModel(context: ParserContext, line: SourceLine): SpecificationAbsentReadModelSyntax | null {
    const match = thenAbsentReadModelPattern.exec(line.content);
    if (match !== null && opensAbsenceKeyBlock(context, line, match)) {
        return { kind: 'SpecificationAbsentReadModelSyntax', name: match[1], key: parseStructuredValue(context, line, undefined), location: locationOf(line) };
    }
    if (match === null || !hasInlineAbsenceKey(match[2])) {
        context.error(DiagnosticCodes.InvalidAbsentReadModelStep, `Invalid absence assertion '${line.content}' - expected 'then no readmodel <ReadModelType> for <key>'`, locationOf(line));
        skipBody(context, line.indent);
        return null;
    }
    const key = parseExactAbsenceKey(context, line, match[2].trim());
    const hasChildren = rejectAbsenceChildren(context, line);
    return hasChildren || key === null ? null : { kind: 'SpecificationAbsentReadModelSyntax', name: match[1], key, location: locationOf(line) };
}

function opensAbsenceKeyBlock(context: ParserContext, line: SourceLine, match: RegExpExecArray): boolean {
    // 'for' ending the line opens the key's members as an indented block.
    return match[2] === undefined && context.peekChild(line.indent) !== undefined;
}

function hasInlineAbsenceKey(key: string | undefined): key is string {
    return key !== undefined && !key.endsWith(' exactly');
}

function isConcreteAbsenceKey(key: ExpressionSyntax | null): key is Extract<ExpressionSyntax, { kind: 'LiteralExpressionSyntax' | 'ObjectExpressionSyntax' | 'CaseValueExpressionSyntax' }> {
    return key !== null && (key.kind === 'LiteralExpressionSyntax' || key.kind === 'ObjectExpressionSyntax' || key.kind === 'CaseValueExpressionSyntax');
}

function parseExactAbsenceKey(context: ParserContext, line: SourceLine, keyText: string): SpecificationAbsentReadModelSyntax['key'] | null {
    const validString = !(keyText.startsWith('"') || keyText.startsWith("'")) || absentKeyStringPattern.test(keyText);
    const key = validString ? parseMappingSource(keyText, locationOf(line), context.valueContext) : null;
    if (isConcreteAbsenceKey(key)) return key;
    context.error(DiagnosticCodes.InvalidAbsentReadModelStep, `Invalid absence key '${keyText}' - expected exactly one concrete value.`, locationOf(line));
    return null;
}

function rejectAbsenceChildren(context: ParserContext, line: SourceLine): boolean {
    let hasChildren = false;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        context.error(DiagnosticCodes.InvalidAbsentReadModelStep, 'An absent read model assertion cannot have child mappings.', locationOf(child));
        hasChildren = true;
    }
    return hasChildren;
}

type RejectQueryDirective = (code: string, message: string, at: SourceLine) => void;

function thenQueryRejection(context: ParserContext): RejectQueryDirective {
    // Legacy documents keep skipping malformed query bodies silently; Exact reports what the native parser reports.
    const exact = context.sourceOptions.numericMode === 'exact';
    return (code, message, at) => {
        if (!exact) return context.skipOpaqueBlock(at.indent);
        context.error(code, message, locationOf(at));
        context.skipBlock(at.indent);
    };
}

function parseThenQuery(context: ParserContext, line: SourceLine): SpecificationQuerySyntax | null {
    const reject = thenQueryRejection(context);
    const match = thenQueryPattern.exec(line.content);
    if (match === null) {
        reject(DiagnosticCodes.InvalidSpecificationQuery, `Invalid 'then query' declaration '${line.content}' - expected 'then query <Query> [exactly]'`, line);
        return null;
    }
    const query: ThenQueryBody = { query: match[1], args: [], results: [], hasArguments: false };
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        parseThenQueryChild(context, child, query, reject);
    }
    return { kind: 'SpecificationQuerySyntax', query: match[1], arguments: query.args, results: query.results, exactly: match[2] !== undefined, location: locationOf(line) };
}

interface ThenQueryBody {
    query: string;
    args: PropertyMappingSyntax[];
    results: SpecificationQueryResultSyntax[];
    hasArguments: boolean;
}

function parseThenQueryChild(context: ParserContext, child: SourceLine, body: ThenQueryBody, reject: RejectQueryDirective): void {
    if (child.content === 'arguments') {
        if (body.hasArguments) reject(DiagnosticCodes.DuplicateSpecificationQueryArguments, `Query assertion '${body.query}' already declares arguments`, child);
        else body.args.push(...parseValues(context.valueContext, child, { nativeIdentifiers: true, queryArgumentsContext: context }));
        body.hasArguments = true;
        return;
    }
    if (child.content === 'result') {
        body.results.push({ kind: 'SpecificationQueryResultSyntax', properties: parseValues(context.valueContext, child, { nativeIdentifiers: true }), exactly: false, location: locationOf(child) });
        return;
    }
    reject(DiagnosticCodes.UnknownSpecificationQueryDirective, `Unexpected '${firstWord(child.content)}' in 'then query' body - expected arguments or result`, child);
}

function skipBody(context: ParserContext, indent: number): void {
    if (context.sourceOptions.numericMode !== 'exact') return context.skipBlock(indent);
    context.skipOpaqueBlock(indent);
}

function parseClock(context: ParserContext, line: SourceLine, keyword: string): SpecificationClockSyntax | null {
    const match = clockPattern.exec(line.content);
    skipBody(context, line.indent);
    if (match === null || match[1] !== keyword) {
        context.error(containsCaseReference(line.content) ? DiagnosticCodes.InvalidSpecificationCaseReference : DiagnosticCodes.InvalidSpecificationClock,
            `Invalid '${keyword} clock' - expected '${keyword} clock "<ISO 8601 instant>"', such as '${keyword} clock "2026-10-05T08:00:00Z"'`, locationOf(line));
        return null;
    }
    return { kind: 'SpecificationClockSyntax', instant: match[2], location: locationOf(line) };
}

function parseGivenGenerated(context: ParserContext, line: SourceLine): SpecificationGeneratedValueSyntax | null {
    const match = givenGeneratedPattern.exec(line.content);
    const block = match === null ? givenGeneratedBlockPattern.exec(line.content) : null;
    if (block !== null) {
        return { kind: 'SpecificationGeneratedValueSyntax', command: block[1], property: block[2], source: parseStructuredValue(context, line, block[3] as StructuredMarker), location: locationOf(line) };
    }
    if (match === null) {
        context.error(DiagnosticCodes.InvalidGeneratedFixture, "Expected 'given generated <Command>.<property> = <value>' with exactly one concrete value.", locationOf(line));
        context.skipBlock(line.indent);
        return null;
    }
    const location = locationOf(line);
    const source = parseConcrete(context, match[3], { ...location, column: location.column + line.content.indexOf(match[3], line.content.indexOf('=') + 1) }, DiagnosticCodes.InvalidGeneratedFixture);
    const child = context.peekChild(line.indent);
    if (child !== undefined) {
        context.error(DiagnosticCodes.InvalidGeneratedFixture, 'A pinned generated value cannot have child directives.', locationOf(child));
        context.skipBlock(line.indent);
    }
    return source === null ? null : { kind: 'SpecificationGeneratedValueSyntax', command: match[1], property: match[2], source, location };
}

function parseCapture(context: ParserContext, line: SourceLine, keyword: string): SpecificationCaptureSyntax | null {
    return parseNamedStep(context, line, {
        regex: capturePattern, code: DiagnosticCodes.InvalidSpecificationCapture, keyword: `${keyword} capture`, expected: `${keyword} capture <Capture>`,
    }, (capture, record) => ({ kind: 'SpecificationCaptureSyntax', capture, record, location: locationOf(line) }));
}

interface NamedStepForm {
    regex: RegExp;
    code: string;
    keyword: string;
    expected: string;
    queryArguments?: boolean;
}

// A step naming one thing on its header line, with '<field> = <value>' lines beneath it.
function parseNamedStep<T>(context: ParserContext, line: SourceLine, form: NamedStepForm, create: (name: string, values: PropertyMappingSyntax[]) => T): T | null {
    const { regex, code, keyword, expected, queryArguments } = form;
    const match = regex.exec(line.content);
    if (match === null) {
        context.error(code, `Invalid '${keyword}' declaration '${line.content}' - expected '${expected}'`, locationOf(line));
        skipBody(context, line.indent);
        return null;
    }
    return create(match[1], parseValues(context, line, { queryArgumentsContext: queryArguments ? context : undefined }));
}

function parseResult(context: ParserContext, line: SourceLine, body: SpecificationBody): void {
    const match = thenResultPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidSpecificationQueryAction, `Invalid 'then result' declaration '${line.content}' - expected 'then result [exactly]'`, locationOf(line));
        skipBody(context, line.indent);
        return;
    }
    body.thenResults.push({ kind: 'SpecificationQueryResultSyntax', properties: parseValues(context, line), exactly: match[1] !== undefined, location: locationOf(line) });
}

function parseReadModelStep(context: ParserContext, line: SourceLine, regex: RegExp, keyword: string): SpecificationReadModelSyntax | undefined {
    const match = regex.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidReadModelStep, `Invalid '${keyword} readmodel' declaration '${line.content}' - expected '${keyword} readmodel <ReadModelType>'`, locationOf(line));
        skipBody(context, line.indent);
        return undefined;
    }
    return {
        kind: 'SpecificationReadModelSyntax',
        name: match[1],
        properties: parseValues(context, line, { inline: match }),
        exactly: keyword === 'then' && match.groups?.exactly !== undefined,
        inlineProperty: match.groups?.property ?? null,
        location: locationOf(line),
    };
}

function parseEventStep(context: ParserContext, line: SourceLine, regex: RegExp, keyword: string): SpecificationEventSyntax | undefined {
    const match = regex.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidEventStep, `Invalid '${keyword}' declaration '${line.content}' - expected '${keyword} <EventType>'`, locationOf(line));
        skipBody(context, line.indent);
        return undefined;
    }
    return { kind: 'SpecificationEventSyntax', eventType: match[1], ...parseValuesWithEventSource(context, line, { inline: match, eventKeyword: keyword }), inlineProperty: match.groups?.property ?? null, location: locationOf(line) };
}

export const specificationStream = sourceStreamPattern('^stream\\s+([A-Za-z_]\\w*)\\.([A-Za-z_]\\w*)$');
const specificationStreamId = pattern('^streamId\\s*=(?!=|>)\\s*(.+)$');

interface OccurrenceOptions {
    generated?: PropertyMappingSyntax[];
    inline?: RegExpExecArray;
    eventKeyword?: string;
}

type OccurrenceRoute = SpecificationStreamSyntax | SpecificationNoStreamSyntax;

interface OccurrenceBody {
    values: PropertyMappingSyntax[];
    eventSource: ExpressionSyntax | null;
    route?: OccurrenceRoute;
}

function parseValuesWithEventSource(context: ParserContext, parent: SourceLine, options: OccurrenceOptions): { values: PropertyMappingSyntax[]; for: ExpressionSyntax | null; stream?: SpecificationStreamSyntax; noStream?: SpecificationNoStreamSyntax; tags?: TagSyntax[]; noTags?: SpecificationNoTagsSyntax } {
    const { generated, inline, eventKeyword } = options;
    const body: OccurrenceBody = { values: [], eventSource: null };
    addInlineValue(context, parent, inline, body.values);
    const tagExpectations = new TagExpectationParser(context, eventKeyword);
    for (let child = context.peekChild(parent.indent); child !== undefined; child = context.peekChild(parent.indent)) {
        context.reader.takeSignificant();
        if (generated !== undefined && generatedFixturePrefix.test(child.content)) {
            addGeneratedFixture(context, child, generated);
            continue;
        }
        const mapping = mappingPattern.exec(child.content);
        if (tagExpectations.tryParseValue(child, mapping, body.values)) continue;
        parseOccurrenceDirective(context, child, body, eventKeyword);
    }
    return { values: body.values, for: body.eventSource, ...occurrenceRouteMembers(body.route), ...tagExpectations.syntax };
}

function occurrenceRouteMembers(route: OccurrenceRoute | undefined): { stream?: SpecificationStreamSyntax; noStream?: SpecificationNoStreamSyntax } {
    if (route === undefined) return {};
    return route.kind === 'SpecificationStreamSyntax' ? { stream: route } : { noStream: route };
}

function addGeneratedFixture(context: ParserContext, line: SourceLine, generated: PropertyMappingSyntax[]): void {
    const fixture = parseConcreteMapping(context, line, generatedFixturePattern, DiagnosticCodes.InvalidGeneratedFixture);
    if (fixture !== null) generated.push(fixture);
}

function parseOccurrenceDirective(context: ParserContext, line: SourceLine, body: OccurrenceBody, eventKeyword: string | undefined): void {
    const keyword = firstWord(line.content);
    if (keyword === 'stream' || line.content.startsWith('no stream')) {
        body.route = parseOccurrenceRoute(context, line, eventKeyword, body.route);
        return;
    }
    if (keyword === 'for') {
        body.eventSource = parseOccurrenceSource(context, line, body.eventSource);
        return;
    }
    const structured = tryParseStructuredMapping(context, line);
    if (structured !== undefined) addFixtureValue(context, body.values, structured);
    else reportInvalidValue(context, line);
}

function parseOccurrenceRoute(context: ParserContext, line: SourceLine, eventKeyword: string | undefined, existing: OccurrenceRoute | undefined): OccurrenceRoute | undefined {
    if (eventKeyword === undefined) {
        context.error(DiagnosticCodes.SpecificationStreamOnCommand, 'A command occurrence cannot declare a route; assert it on a then event.', locationOf(line));
        context.skipBlock(line.indent);
        return existing;
    }
    if (existing !== undefined) {
        context.error(DiagnosticCodes.InvalidSpecificationStream, 'An event occurrence declares at most one stream or no stream directive.', locationOf(line));
        context.skipBlock(line.indent);
        return existing;
    }
    const route = specificationStream.exec(line.content);
    if (isNoStreamExpectation(line, eventKeyword)) {
        const noStream: SpecificationNoStreamSyntax = { kind: 'SpecificationNoStreamSyntax', location: locationOf(line) };
        rejectSpecificationRouteChildren(context, line);
        return noStream;
    }
    if (route !== null) return parseSpecificationStream(context, line, route);
    context.error(DiagnosticCodes.InvalidSpecificationStream, "Expected 'stream Source.Stream', or 'no stream' on a then event.", locationOf(line));
    context.skipBlock(line.indent);
    return undefined;
}

function isNoStreamExpectation(line: SourceLine, eventKeyword: string): boolean {
    return line.content === 'no stream' && (eventKeyword === 'then' || eventKeyword === 'when redelivered');
}

function parseOccurrenceSource(context: ParserContext, line: SourceLine, existing: ExpressionSyntax | null): ExpressionSyntax | null {
    const source = line.content.substring('for'.length).trim();
    if (source.length === 0) {
        context.error(DiagnosticCodes.InvalidSpecificationEventSource, 'Invalid event-source assertion \'for\' - expected \'for <value>\'', locationOf(line));
        return existing;
    }
    if (existing !== null) {
        context.error(DiagnosticCodes.DuplicateSpecificationEventSource, 'A specification step can declare its event-source assertion only once', locationOf(line));
        return existing;
    }
    return parseMappingSource(source, locationOf(line), context);
}

type SpecificationStreamId =
    | { kind: 'scalar'; value: PropertyMappingSyntax }
    | { kind: 'parts'; parts: PropertyMappingSyntax[]; location: SourceLocation };

export function parseSpecificationStream(context: ParserContext, header: SourceLine, route: RegExpExecArray): SpecificationStreamSyntax {
    let id: SpecificationStreamId | undefined;
    for (let child = context.peekChild(header.indent); child !== undefined; child = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        id = parseSpecificationStreamId(context, child, id !== undefined) ?? id;
    }
    const streamId = id?.kind === 'scalar' ? id.value : null;
    const streamIdParts = id?.kind === 'parts' ? id.parts : [];
    const directiveLocations: Record<string, SourceLocation> = id?.kind === 'parts' ? { streamId: id.location } : {};
    return { kind: 'SpecificationStreamSyntax', eventSource: route[1], stream: route[2], streamId, streamIdParts, directiveLocations,
        referenceLocation: { ...locationOf(header), column: header.indent + 1 + header.content.indexOf(route[1], 'stream'.length) },
        referenceLength: route[1].length + 1 + route[2].length, location: locationOf(header) };
}

function parseSpecificationStreamId(context: ParserContext, line: SourceLine, alreadyDeclared: boolean): SpecificationStreamId | undefined {
    const block = line.content === 'streamId';
    const mapping = block ? null : specificationStreamId.exec(line.content);
    if (alreadyDeclared) return rejectStreamId(context, line);
    if (block) return { kind: 'parts', location: locationOf(line), parts: parseSpecificationStreamIdParts(context, line) };
    if (mapping === null) return rejectStreamId(context, line);
    const location = { ...locationOf(line), column: line.indent + 1 + line.content.indexOf(mapping[1], line.content.indexOf('=') + 1) };
    const value: PropertyMappingSyntax = { kind: 'PropertyMappingSyntax', property: 'streamId', source: parseMappingSource(mapping[1], location, context), location: locationOf(line) };
    rejectSpecificationRouteChildren(context, line);
    return { kind: 'scalar', value };
}

function parseSpecificationStreamIdParts(context: ParserContext, line: SourceLine): PropertyMappingSyntax[] {
    return parseRouteParts(context, line, DiagnosticCodes.InvalidSpecificationStream).map(part => part.source.kind === 'PathExpressionSyntax' && part.source.path.startsWith('case.')
        ? { ...part, source: parseMappingSource(part.source.path, part.source.location, context) } : part);
}

function rejectStreamId(context: ParserContext, line: SourceLine): undefined {
    context.error(DiagnosticCodes.InvalidSpecificationStream, "Declare either one 'streamId = <literal>' mapping or one streamId part block.", locationOf(line));
    context.skipBlock(line.indent);
    return undefined;
}

export function rejectSpecificationRouteChildren(context: ParserContext, line: SourceLine): void {
    const child = context.peekChild(line.indent);
    if (child !== undefined) {
        context.error(DiagnosticCodes.InvalidSpecificationStream, 'This directive cannot have children.', locationOf(child));
        context.skipBlock(line.indent);
    }
}

interface ValueOptions {
    nativeIdentifiers?: boolean;
    inline?: RegExpExecArray;
    queryArgumentsContext?: ParserContext;
}

function parseValues(context: ParserContext, parent: SourceLine, options: ValueOptions = {}): PropertyMappingSyntax[] {
    const { nativeIdentifiers = false, inline, queryArgumentsContext } = options;
    const values: PropertyMappingSyntax[] = [];
    addInlineValue(context, parent, inline, values);
    for (let child = context.peekChild(parent.indent); child !== undefined; child = context.peekChild(parent.indent)) {
        context.reader.takeSignificant();
        const value = parseFixtureValue(context, child, nativeIdentifiers);
        if (value === undefined) continue;
        if (queryArgumentsContext !== undefined) addQueryArgument(queryArgumentsContext, values, value);
        else addFixtureValue(context, values, value);
    }
    return values;
}

function parseFixtureValue(context: ParserContext, line: SourceLine, nativeIdentifiers: boolean): PropertyMappingSyntax | undefined {
    const regex = nativeIdentifiers || context.sourceOptions.numericMode === 'exact' ? nativeMappingPattern : mappingPattern;
    const mapping = regex.exec(line.content);
    if (mapping !== null) return mappingOf(context, line, mapping, nativeIdentifiers);
    const structured = tryParseStructuredMapping(context, line);
    if (structured === undefined) reportInvalidValue(context, line);
    return structured;
}

function reportInvalidValue(context: ParserContext, line: SourceLine): void {
    context.error(DiagnosticCodes.InvalidSpecificationValue, `Invalid property mapping '${line.content}' - expected '<property> = <value>'`, locationOf(line), diagnosticText('text', line.content));
}

function addQueryArgument(context: ParserContext, values: PropertyMappingSyntax[], value: PropertyMappingSyntax): void {
    if (values.some(existing => existing.property === value.property)) {
        context.error(DiagnosticCodes.UnknownSpecificationQueryArgument, `Query argument '${value.property}' is repeated.`, value.location, diagnosticText('argument', value.property));
    }
    values.push(value);
}

function mappingOf(context: ParserContext, line: SourceLine, match: RegExpExecArray, nativeIdentifiers = false): PropertyMappingSyntax {
    return { kind: 'PropertyMappingSyntax', property: match[1], source: parseMappingSource(match[2], locationOf(line), context, nativeIdentifiers), location: locationOf(line) };
}

const lifecycleWhenStart = pattern('^when\\s+start\\s+(.+)$');
const lifecycleOutcome = pattern('^outcome\\s+([A-Za-z_]\\w*)\\s+([A-Za-z_]\\w*)$');
const lifecycleThen = pattern('^then\\s+(is|sends|invokes|starts|completes|fails\\s+at|waits\\s+at)(?:\\s+([A-Za-z_]\\w*(?:\\.[A-Za-z_]\\w*)?))?$');

const lifecycleExpectationKinds: Readonly<Partial<Record<string, LifecycleExpectationKind>>> = {
    is: 'State',
    sends: 'Sends',
    invokes: 'Sends',
    starts: 'Starts',
    completes: 'Completes',
    'fails at': 'Fails',
    'waits at': 'Waits',
};

function lifecycleExpectation(line: SourceLine): LifecycleExpectationSyntax | undefined {
    const match = lifecycleThen.exec(line.content);
    if (match === null) return undefined;
    const expectation = lifecycleExpectationKinds[match[1].replace(/\s+/g, ' ')] ?? 'Waits';
    if (match[2]?.includes('.') === true && expectation !== 'Sends') return undefined;
    if ((match[2] !== undefined) === (expectation === 'Completes')) return undefined;
    return { kind: 'LifecycleExpectationSyntax', expectation, target: match[2] ?? null, location: locationOf(line) };
}

interface LifecycleBody {
    name: string;
    code: string;
    description: string | null;
    given: SpecificationEventSyntax[];
    whenAppended: SpecificationEventSyntax | null;
    whenStarted: ExpressionSyntax | null;
    whenDeclared: boolean;
    outcomes: LifecycleOutcomeSyntax[];
    then: LifecycleExpectationSyntax[];
    directiveLocations: Record<string, SourceLocation>;
}

// A specification written inside a statemachine or a workflow - the port of C# SpecificationParser.ParseLifecycle.
export function parseLifecycleSpecification(context: ParserContext, header: SourceLine, code: string): LifecycleSpecificationSyntax {
    const match = specificationHeader.exec(header.content);
    if (match === null) {
        context.error(code, `Invalid specification '${header.content}' - expected 'specification <Name>'.`, locationOf(header));
        skipBody(context, header.indent);
        return { kind: 'LifecycleSpecificationSyntax', name: '', description: null, given: [], whenAppended: null, whenStarted: null, outcomes: [], then: [], location: locationOf(header) };
    }
    const body: LifecycleBody = {
        name: match[1], code, description: null, given: [], whenAppended: null, whenStarted: null, whenDeclared: false,
        outcomes: [], then: [], directiveLocations: {},
    };
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        parseLifecycleDirective(context, line, body);
    }
    const { name, description, given, whenAppended, whenStarted, outcomes, then, directiveLocations } = body;
    return { kind: 'LifecycleSpecificationSyntax', name, description, given, whenAppended, whenStarted, outcomes, then, location: locationOf(header), directiveLocations };
}

function parseLifecycleDirective(context: ParserContext, line: SourceLine, body: LifecycleBody): void {
    const keyword = firstWord(line.content);
    if (keyword === 'description') {
        body.description = parseDescription(context, line, body.description, `Specification '${body.name}'`);
        body.directiveLocations.description ??= locationOf(line);
        return;
    }
    if (keyword === 'given') {
        const fact = parseEventStep(context, line, givenPattern, 'given');
        if (fact !== undefined) body.given.push(fact);
        return;
    }
    if (keyword === 'when') return parseLifecycleWhen(context, line, body);
    if (keyword === 'outcome') return parseLifecycleOutcome(context, line, body);
    if (keyword === 'then') return parseLifecycleThen(context, line, body);
    context.error(body.code, `Unexpected '${line.content}' in specification '${body.name}' - expected description, given, when, outcome or then.`, locationOf(line));
    context.skipBlock(line.indent);
}

function parseLifecycleWhen(context: ParserContext, line: SourceLine, body: LifecycleBody): void {
    if (body.whenDeclared) {
        context.error(body.code, `Specification '${body.name}' already declares a 'when'.`, locationOf(line));
        skipBody(context, line.indent);
        return;
    }
    body.whenDeclared = true;
    const start = lifecycleWhenStart.exec(line.content);
    if (start !== null) {
        const index = line.content.indexOf(start[1], 'when start'.length);
        body.whenStarted = parseMappingSource(start[1].trim(), sourceLocation(line.number, line.indent + (line.contentOffset ?? 0) + 1 + index, line.path), context);
    } else if (line.content.startsWith('when append')) {
        body.whenAppended = parseEventStep(context, line, whenAppendPattern, 'when append') ?? null;
    } else {
        context.error(body.code, `Invalid '${line.content}' - expected 'when append <Event>' or 'when start <key>'.`, locationOf(line));
        skipBody(context, line.indent);
    }
}

function parseLifecycleOutcome(context: ParserContext, line: SourceLine, body: LifecycleBody): void {
    const outcome = lifecycleOutcome.exec(line.content);
    if (outcome !== null) body.outcomes.push({ kind: 'LifecycleOutcomeSyntax', node: outcome[1], outlet: outcome[2], location: locationOf(line) });
    else context.error(body.code, `Invalid outcome '${line.content}' - expected 'outcome <Node> <outlet>'.`, locationOf(line));
    rejectOperationChildren(context, line, body.code, 'An outcome cannot have children.');
}

function parseLifecycleThen(context: ParserContext, line: SourceLine, body: LifecycleBody): void {
    const expectation = lifecycleExpectation(line);
    if (expectation === undefined) {
        context.error(body.code, `Invalid '${line.content}' - expected 'then is <State>', 'then invokes <Command>', 'then starts <Workflow>', 'then completes', 'then fails at <Node>' or 'then waits at <Node>'.`, locationOf(line));
    } else {
        body.then.push(expectation);
        if (expectation.expectation === 'Sends' && line.content.startsWith('then sends')) context.warning(DiagnosticCodes.LegacyInlineCodeFence, "'then sends' is deprecated - use 'then invokes <Command>'.", locationOf(line));
    }
    rejectOperationChildren(context, line, body.code, 'A then line cannot have children.');
}
