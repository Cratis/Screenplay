// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { specificationCaseOrigins, ExpressionSyntax, PropertyMappingSyntax, SpecificationCallerSyntax, SpecificationEventSyntax, SpecificationQuerySyntax, SpecificationReadModelSyntax, SpecificationRedeliverySyntax, SpecificationSyntax } from '@cratis/screenplay-compiler';
import { emptyGuid } from '../Document/identity';
import { ReadModelItemDocument, SliceSpecificationDocument, SpecificationCallerDocument, SpecificationReadModelDocument, SpecificationScreenplayMetadata, SpecificationStepDocument } from '../Document/EventModelDocument';
import { expressionText } from './expressionText';
import { EventOwners } from './EventOwners';
import { proseOf } from './proseOf';
import { SliceScope } from './SliceScope';

// A slice's specifications as the board shows them - the port of Studio's SpecificationSyntaxVisitor. A
// step's event points at its producer when the model declares one. A literal value is carried as it is; a path
// or a context expression names something resolved while the application runs, so it is carried as written.
// A State Change slice's own command is drawn once by the board: a specification's When that names it - by
// name, or by the id it points at - is that same card, with the values the specification sets on it.
// An appended event is the board's When event, the only card in that row. The first fixture of one of the
// slice's own read models, its main one before the others, is the board's given or then read model, its values
// on that card; every other fixture - of another read model, a second one, or an 'exactly' match the card cannot say - stays in the title.
export function toSpecifications(
    specifications: readonly SpecificationSyntax[], scope: SliceScope, owners: EventOwners, commandId: string | undefined,
    readModels: readonly Pick<ReadModelItemDocument, 'id' | 'name'>[] = []): SliceSpecificationDocument[] {
    return specifications.map(specification => {
        const givenReadModel = readModels.find(readModel => specification.givenReadModels.some(model => model.name === readModel.name));
        const givenOnCard = specification.givenReadModels.find(model => model.name === givenReadModel?.name);
        const expected = specification.thenReadModels.filter(model => !model.exactly);
        const thenReadModel = readModels.find(readModel => expected.some(model => model.name === readModel.name));
        const thenOnCard = expected.find(model => model.name === thenReadModel?.name);
        const query = specification.when === null ? performedQuery(specification) : undefined;
        const at = (kind: string, index: number) => scope.idOf(`specification:${specification.name}:${kind}`, String(index));
        const step = (event: SpecificationEventSyntax, kind: string, index: number): SpecificationStepDocument => ({
            id: at(kind, index),
            name: factName(event),
            eventId: owners.idFor(event.eventType) ?? emptyGuid,
            values: valuesOf(event.values),
        });
        const document: SliceSpecificationDocument = {
            id: scope.idOf('specification', specification.name),
            name: specificationName(specification, [givenOnCard, thenOnCard], query),
            given: specification.given.map((event, index) => step(event, 'given', index)),
            thenEvents: specification.thenEvents.map((event, index) => step(event, 'then', index)),
            thenErrors: [
                ...specification.thenErrors.map((error, index) => error.name !== null && error.name.trim().length > 0
                    ? { id: at('error', index), name: 'error', message: error.name }
                    : { id: at('error', index), name: 'error' }),
                ...(specification.thenDenied == null ? [] : [{ id: at('denied', 0), name: 'denied' }]),
            ],
            ...proseOf({ description: specification.description }),
            collapsed: false,
        };
        const metadata: SpecificationScreenplayMetadata = {};
        if (specification.givenCaller != null) document.caller = callerOf(specification.givenCaller);
        if (specification.givenReadModels.length) {
            metadata.givenReadModels = specification.givenReadModels.map(model => ({ name: model.name, values: valuesOf(model.properties), exactly: model.exactly }));
        }
        if (givenOnCard !== undefined) document.givenReadModel = readModelOf(givenOnCard, at('given readmodel', 0), givenReadModel!);
        if (specification.thenReadModels.length) {
            metadata.thenReadModels = specification.thenReadModels.map(model => ({ name: model.name, values: valuesOf(model.properties), exactly: model.exactly }));
        }
        if (thenOnCard !== undefined) document.thenReadModel = readModelOf(thenOnCard, at('then readmodel', 0), thenReadModel!);
        if (specification.whenAppended !== null) {
            const appended = specification.whenAppended;
            document.whenEvent = { id: at('when', 0), name: factName(appended), eventId: owners.idFor(appended.eventType) ?? emptyGuid, values: valuesOf(appended.values) };
            if (appended.for != null) document.whenEvent.eventSourceId = String(valueOf(appended.for));
        }
        if (specification.whenRedelivered != null) {
            const action = specification.whenRedelivered;
            metadata.whenRedelivered = { eventType: action.eventType, reaction: action.reaction, values: valuesOf(action.values) };
            if (action.for != null) metadata.whenRedelivered.for = valueOf(action.for);
        }
        if (specification.thenNoEvents) document.thenNoEvents = metadata.thenNoEvents = true;
        if (specification.thenEventsInAnyOrder) document.thenEventsInAnyOrder = true;
        if (specification.thenNoResult != null) metadata.thenNoResult = true;
        if (Object.keys(metadata).length > 0) document.screenplay = metadata;
        if (specification.thenReturns != null) {
            document.thenReturns = specification.thenReturns.kind === 'ScalarSpecificationReturnSyntax'
                ? { value: valueOf(specification.thenReturns.value) }
                : { fields: valuesOf(specification.thenReturns.fields) };
        }
        if (specification.thenAbsentReadModels?.length) {
            document.thenAbsentReadModels = specification.thenAbsentReadModels.map(absent => ({ name: absent.name, key: valueOf(absent.key) }));
        }
        if (specification.when !== null) {
            const when = { id: at('when', 0), name: specification.when.commandType, values: valuesOf(specification.when.values) };
            document.when = commandId === undefined ? when : { ...when, commandId };
            if (specification.when.generatedValues?.length) document.when.generatedValues = valuesOf(specification.when.generatedValues);
        } else if (query !== undefined) {
            const declared = owners.queryFor(query.query, scope.path.split(/[/#]/));
            document.whenQuery = { queryItemId: declared?.id ?? emptyGuid, name: query.query, arguments: valuesOf(query.arguments) };
            const rows = resultRows(specification.thenResults, declared?.resultName ?? query.query, readModels, at);
            if (rows.length > 0) document.thenReadModels = rows;
        } else {
            const action = actionOf(specification);
            if (action !== undefined) document.when = { id: at('when', 0), ...action };
        }
        return document;
    });
}

// In query mode the board draws the array, even for one row of one of the slice's own read models.
function resultRows(rows: SpecificationSyntax['thenResults'], name: string, readModels: readonly Pick<ReadModelItemDocument, 'name' | 'id'>[],
    at: (kind: string, index: number) => string): SpecificationReadModelDocument[] {
    const readModelItemId = readModels.find(readModel => readModel.name === name)?.id ?? emptyGuid;
    return rows.map((row, index) => ({ id: at('then result', index), readModelItemId, name, values: valuesOf(row.properties) }));
}

// The query a specification performs: its 'when query', or the one query a rejection is expected from. The board
// draws it as the When query card, with its arguments - not as a command, and not beside the slice's events.
function performedQuery(specification: SpecificationSyntax): { query: string; arguments: readonly PropertyMappingSyntax[] } | undefined {
    if (specification.whenRedelivered != null || specification.whenClock !== null || specification.whenTrigger !== null || specification.whenCapture !== null) return undefined;
    if (specification.whenQuery !== null) return specification.whenQuery;
    if (specification.thenErrors.length !== 1) return undefined;
    const [query, ...others] = specification.thenQueries ?? [];
    return query === undefined || others.length > 0 || query.results.length > 0 ? undefined : query;
}

// What sets a specification off when it is neither a command, an appended event nor a query. The board has one
// place for the action, so the kind is part of its name - 'clock 2026-10-05T08:00:00Z', 'trigger DirectoryChanged' - and the values travel
// with it as a command's would.
function actionOf(specification: SpecificationSyntax): { name: string; values: Record<string, unknown> } | undefined {
    if (specification.whenRedelivered != null) return { name: redeliveryText(specification.whenRedelivered), values: valuesOf(specification.whenRedelivered.values) };
    if (specification.whenClock !== null) return { name: `clock ${specification.whenClock.instant}`, values: {} };
    if (specification.whenTrigger !== null) return { name: `trigger ${specification.whenTrigger.trigger}`, values: valuesOf(specification.whenTrigger.values) };
    if (specification.whenCapture !== null) return { name: `capture ${specification.whenCapture.capture}`, values: valuesOf(specification.whenCapture.record) };
    return undefined;
}

// The board renders the specification name in its header. Everything the specification states that the cards
// cannot say stays in the title - except its authored routing, which is a per-specification information
// annotation (see specificationRouteAnnotations) so a route never lengthens the header.
function specificationName(specification: SpecificationSyntax, onCards: readonly (SpecificationReadModelSyntax | undefined)[], performed: ReturnType<typeof performedQuery>): string {
    const origin = specificationCaseOrigins.get(specification);
    const title = origin === undefined ? specification.name : `${origin.table} — ${origin.case}`;
    const details: string[] = [];
    for (const model of specification.givenReadModels.filter(model => !onCards.includes(model))) {
        details.push(`given readmodel ${model.name} { ${mappingText(model.properties)} }`);
    }
    for (const model of specification.thenReadModels.filter(model => !onCards.includes(model))) {
        details.push(`then readmodel ${model.name}${model.exactly ? ' exactly' : ''} { ${mappingText(model.properties)} }`);
    }
    for (const answer of specification.givenAbilityAnswers ?? []) {
        const detail = answer.answer === 'returns' ? `returns { ${mappingText(answer.values)} }` : answer.answer === 'fails' ? `fails${answer.reason === null ? '' : ` "${answer.reason}"`}` : `answers ${answer.outcome ?? ''}`;
        details.push(`given ${answer.ability} ${detail}`);
    }
    details.push(...givenContextDetails(specification));
    for (const graph of specification.givenGraphs ?? []) details.push(graphText('given', graph));
    if (specification.whenRedelivered != null) details.push(`when ${redeliveryTitle(specification.whenRedelivered)}`);
    if (specification.thenNoEvents) details.push('then no events');
    if (specification.thenNoResult != null) details.push('then no result');
    for (const row of specification.thenResults.filter(result => result.exactly)) {
        details.push(`then result exactly { ${mappingText(row.properties)} }`);
    }
    for (const graph of specification.thenGraphs ?? []) details.push(graphText('then', graph));
    for (const query of specification.thenQueries ?? []) {
        // A rejected query already shown on the When card does not need a second summary.
        if (query !== performed) details.push(queryExpectationText(query, specification.thenDenied != null));
    }
    for (const invocation of specification.thenInvocations ?? []) {
        details.push(`then invokes ${invocation.command}${invocation.values.length === 0 ? '' : ` { ${mappingText(invocation.values)} }`}`);
    }
    if (specification.when?.generatedValues?.length) {
        details.push(`generated (not request inputs): ${mappingText(specification.when.generatedValues)}`);
    }
    const returns = specification.thenReturns;
    if (returns != null) {
        details.push(returns.kind === 'ScalarSpecificationReturnSyntax'
            ? `then returns ${expressionText(returns.value)}`
            : `then returns { ${mappingText(returns.fields)} }`);
    }
    for (const absent of specification.thenAbsentReadModels ?? []) {
        details.push(`then no readmodel ${absent.name} for ${expressionText(absent.key)}`);
    }
    if (details.length === 0) return title;
    return `${origin === undefined ? specificationTitle(title) : title} — ${details.join(' | ')}`;
}

function givenContextDetails(specification: SpecificationSyntax): string[] {
    const details: string[] = [];
    if (specification.givenClock !== null) details.push(`given clock ${specification.givenClock.instant}`);
    if (specification.givenTimeZone != null) details.push(`given time zone ${specification.givenTimeZone.id}`);
    for (const capture of specification.givenCaptures) {
        details.push(`given capture ${capture.capture} { ${mappingText(capture.record)} }`);
    }
    for (const generated of specification.givenGenerated ?? []) {
        details.push(`given generated ${generated.command}.${generated.property} = ${expressionText(generated.source)}`);
    }
    if (specification.givenIdentity != null) {
        const { subject, name, userName } = specification.givenIdentity;
        const fields = Object.entries({ subject, name, userName }).flatMap(([field, value]) => value === null ? [] : [`${field} = ${JSON.stringify(value)}`]);
        details.push(`given identity { ${fields.join(', ')} }`);
    }
    return details;
}

function graphText(phase: 'given' | 'then', spec: NonNullable<SpecificationSyntax['givenGraphs']>[number]): string {
    const elements = spec.elements.map(element => {
        const target = element.kind === 'SpecificationGraphNodeSyntax'
            ? `node ${element.label} ${expressionText(element.key)}`
            : `edge ${element.type} from ${expressionText(element.source)} to ${expressionText(element.target)}${element.identity == null ? '' : ` identified by ${expressionText(element.identity)}`}`;
        const properties = element.properties.length > 0 ? ` { ${mappingText(element.properties)} }` : '';
        return `${element.absent ? 'no' : 'has'} ${target}${properties}`;
    });
    return `${phase} graph ${spec.graph}${elements.length === 0 ? '' : ` (${elements.join('; ')})`}`;
}

function queryExpectationText(query: SpecificationQuerySyntax, denied: boolean): string {
    const args = query.arguments.length === 0 ? '' : ` (${mappingText(query.arguments)})`;
    const call = `then query ${query.query}${query.exactly ? ' exactly' : ''}${args}`;
    if (denied) return `${call} is denied`;
    const results = query.results.length === 0 ? 'nothing' : query.results.map(row => `{ ${mappingText(row.properties)} }`).join(', ');
    return `${call} returns ${results}`;
}

// A non-query specification shows the fixture's values on the slice's read model card.
function readModelOf(model: SpecificationReadModelSyntax, id: string, card: Pick<ReadModelItemDocument, 'id' | 'name'>): SpecificationReadModelDocument {
    return { id, readModelItemId: card.id, name: model.name, values: valuesOf(model.properties) };
}

// The redelivery as the title states it: the event, the reaction and the occurrence selector, without its routing.
function redeliveryTitle(action: SpecificationRedeliverySyntax): string {
    return `redelivered ${action.eventType} to ${action.reaction}${action.for == null ? '' : ` for ${expressionText(action.for)}`}`;
}

export function redeliveryText(action: SpecificationRedeliverySyntax): string {
    return `redelivered ${action.eventType} to ${action.reaction}${action.stream || action.noStream ? ` — ${routeDetails(action)}` : action.for == null ? '' : ` for ${expressionText(action.for)}`}`;
}

export function mappingText(values: readonly PropertyMappingSyntax[]): string {
    return values.map(value => `${value.property} = ${expressionText(value.source)}`).join(', ');
}

// Match the pinned board's unexported specificationTitle before adding spaces in route summaries.
function specificationTitle(name: string): string {
    if (/\s/.test(name)) return name;
    return name
        .replace(/(\p{Ll})(\p{Lu})/gu, '$1 $2')
        .replace(/(\p{Lu}+)(\p{Lu}\p{Ll})/gu, '$1 $2')
        .replace(/(\p{L})(\d)/gu, '$1 $2')
        .replace(/(\d)(\p{L})/gu, '$1 $2');
}

// Card names are plain text, not HTML. The specification's route annotations also carry these details
// because an owned event's current name takes precedence over the step name on the board.
export const routeAvailability = 'Admitted by ESM v8; the board displays authored routing, not a specification execution result.';

function factName(event: SpecificationEventSyntax): string {
    if (!event.stream && !event.noStream) return event.eventType;
    return `${event.eventType} — ${routeDetails(event)}; ${routeAvailability}`;
}

export function routeDetails(event: Pick<SpecificationEventSyntax, 'for' | 'stream' | 'noStream'>): string {
    const route = event.stream;
    return [event.for ? `for ${expressionText(event.for)}` : '',
        route ? `stream ${route.eventSource}.${route.stream}` : 'no stream',
        route?.streamId ? `streamId = ${expressionText(route.streamId.source)}` : route?.streamIdParts.length ? `streamId ${mappingText(route.streamIdParts)}` : ''].filter(Boolean).join('; ');
}

function callerOf(caller: SpecificationCallerSyntax): SpecificationCallerDocument {
    // A Map keeps claim types such as '__proto__' and 'toString' as the data they are.
    const claims = new Map<string, string>();
    caller.claims.forEach(claim => claims.set(claim.type, claims.has(claim.type) ? `${claims.get(claim.type)}, ${claim.value}` : claim.value));
    return { authenticated: caller.authenticated, roles: [...caller.roles], claims: Object.fromEntries(claims) };
}

function valuesOf(values: readonly PropertyMappingSyntax[]): Record<string, unknown> {
    return Object.fromEntries(values.map(value => [value.property, valueOf(value.source)]));
}

function valueOf(expression: ExpressionSyntax): unknown {
    return expression.kind === 'LiteralExpressionSyntax' ? expression.value : expressionText(expression);
}
