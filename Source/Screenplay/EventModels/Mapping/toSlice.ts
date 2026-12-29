// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { dependencySourcesOf, eventDeclarations, CommandSyntax, ConditionSyntax, EventVisibility, ProjectionSyntax, QueryParameterSyntax, SliceSyntax } from '@cratis/screenplay-compiler';
import {
    CommandItemDocument, EventItemDocument, EventItemVisibility, QueryItemDocument, QueryParameterType, ReadModelItemDocument, SliceAnnotationDocument, SliceDocument, SliceStatus, SliceType,
} from '../Document/EventModelDocument';
import { toUserExperience } from '../Prototypes/toUserExperience';
import { capturedEvents, consumedEvents } from './consumedEvents';
import { EventConstraint } from './EventConstraint';
import { EventOwners } from './EventOwners';
import { producedEvents } from './producedEvents';
import { proseOf } from './proseOf';
import { readModelSchemaFromProjection } from './readModelSchemaFromProjection';
import { SliceScope } from './SliceScope';
import { toAutomationTrigger } from './toAutomationTrigger';
import { toCaptureSource, toCaptureTrigger } from './toCaptureSource';
import { toCommand } from './toCommand';
import { toOperations } from './toOperations';
import { specificationRouteAnnotations } from './specificationRouteAnnotations';
import { toSpecifications } from './toSpecifications';

const sliceTypes: Record<SliceSyntax['type'], number> = {
    StateChange: SliceType.stateChange,
    StateView: SliceType.stateView,
    Automation: SliceType.automation,
    Translate: SliceType.translator,
};

// One slice as the board draws it - the port of Studio's SliceSyntaxVisitor. A State View has no command
// and shows its read models; every slice that is not a State Change also shows the events it produces through
// its reactions and captures, and the events it consumes, pointing back at the slice that produces each. An
// automation shows the command it invokes, and a translation what its captures read.
export function toSlice(slice: SliceSyntax, scope: SliceScope, sortOrder: number, owners: EventOwners, audience: readonly string[], gateNote: string | null = null): SliceDocument {
    const sliceType = sliceTypes[slice.type];
    const isStateView = slice.type === 'StateView';
    const command = isStateView ? undefined : commandOf(slice, scope, owners);
    const readModel = isStateView ? readModelOf(slice, scope, owners) : undefined;
    const additionalReadModels = readModel === undefined ? [] : additionalReadModelsOf(slice, scope, owners, readModel.name);
    const document: SliceDocument = {
        id: scope.id,
        name: slice.name,
        sliceType,
        description: [slice.description ?? '', ...(dependencySourcesOf(slice).reducers ?? []).filter(reducer => reducer.from != null).map(reducer => `Reducer ${reducer.name}: Observes ${reducer.from!.eventSource}${reducer.from!.stream ? `.${reducer.from!.stream}` : ''}`)].filter(Boolean).join('\n'),
        ...proseOf({ documentation: slice.documentation }),
        status: SliceStatus.notStarted,
        collapsed: false,
        sortOrder,
        externalEvents: slice.captures.map(capture => toCaptureSource(capture, scope)),
        events: eventsOf(slice, scope, owners),
        queries: queriesOf(slice, scope, owners),
        actors: toUserExperience(slice.screens, audience),
        specifications: toSpecifications(slice.specifications, scope, owners, command?.id, readModel === undefined ? [] : [readModel, ...additionalReadModels]),
        commentCount: 0,
    };
    if (slice.direction != null) document.direction = slice.direction;
    const annotations = [...specificationRouteAnnotations(slice.specifications, document.specifications), ...readModelPlacementAnnotations(slice), ...(gateNote === null ? [] : [{ severity: 'information' as const, message: gateNote }])];
    if (annotations.length > 0) document.annotations = annotations;
    if (command !== undefined) {
        document.command = command;
    }
    if (readModel !== undefined) {
        document.readModel = readModel;
    }
    if (additionalReadModels.length > 0) {
        document.additionalReadModels = additionalReadModels;
    }
    const trigger = slice.type === 'Automation' || slice.type === 'Translate'
        ? toAutomationTrigger(slice.reactions, owners) ?? (slice.captures.length > 0 ? toCaptureTrigger(slice.captures[0]) : undefined)
        : undefined;
    if (trigger !== undefined) {
        document.automationTrigger = trigger;
    }
    const operations = toOperations(slice, scope);
    if (operations.length > 0) {
        document.operations = operations;
    }
    return document;
}

function eventsOf(slice: SliceSyntax, scope: SliceScope, owners: EventOwners): EventItemDocument[] {
    const constraintsByEvent = new Map<string, EventConstraint[]>();
    for (const rule of slice.constraints) {
        for (const constraint of [rule, ...rule.additionalRules]) {
            if (constraint.kind === 'FileConstraintSyntax') continue;
            const name = constraint.event.toLowerCase();
            const rules = constraintsByEvent.get(name) ?? [];
            rules.push(constraint.kind === 'IntervalConstraintSyntax' ? { ...constraint, message: rule.message } : constraint);
            constraintsByEvent.set(name, rules);
        }
    }
    const declared = eventDeclarations(slice).filter(event => event.name.trim().length > 0).map(event => withConstraints({
        id: scope.idOf('event', event.name),
        name: event.name,
        ...proseOf(event),
        schema: owners.schemas.forProperties(event.properties),
        ...(event.visibility === EventVisibility.Public ? { visibility: EventItemVisibility.public } : {}),
        ...(event.origin != null ? { origin: event.origin } : {}),
    }, constraintsByEvent.get(event.name.toLowerCase()) ?? []));
    if (slice.type === 'StateChange') {
        return [...declared, ...placedEvents(slice, scope, owners, new Set(declared.map(event => event.name.toLowerCase())))];
    }
    const declaredNames = new Set(declared.map(event => event.name.toLowerCase()));
    const produced = producedEvents(slice, owners.productions).filter(name => !declaredNames.has(name.toLowerCase())).map(name => {
        declaredNames.add(name.toLowerCase());
        return { id: scope.idOf('produces', name), name, schema: owners.schemaFor(name) } satisfies EventItemDocument;
    });
    const captured = new Set(capturedEvents(slice).map(name => name.toLowerCase()));
    const consumed = consumedEvents(slice).filter(name => !declaredNames.has(name.toLowerCase())).map(name => {
        const producer = owners.idFor(name);
        // 'source events' consumes another application's public events.
        const event: EventItemDocument = { id: scope.idOf('consumes', name), name, schema: owners.schemaFor(name), ...(captured.has(name.toLowerCase()) ? { visibility: EventItemVisibility.public } : {}) };
        return producer === undefined ? event : { ...event, sourceEventId: producer };
    });
    const shown = new Set([...declaredNames, ...consumed.map(event => event.name.toLowerCase())]);
    return [...declared, ...produced, ...consumed, ...placedEvents(slice, scope, owners, shown)];
}

// 'shows event <Name>' draws a linked copy of an event declared in another slice, pointing back at its declaration.
function placedEvents(slice: SliceSyntax, scope: SliceScope, owners: EventOwners, shown: ReadonlySet<string>): EventItemDocument[] {
    const seen = new Set(shown);
    return (slice.placements ?? [])
        .filter(placement => placement.syntaxKind === 'Event' && !seen.has(placement.name.toLowerCase()) && seen.add(placement.name.toLowerCase()) !== undefined)
        .map(placement => {
            const event: EventItemDocument = { id: scope.idOf('shows', placement.name), name: placement.name, schema: owners.schemaFor(placement.name) };
            const declaration = owners.idFor(placement.name);
            return declaration === undefined ? event : { ...event, sourceEventId: declaration };
        });
}

// A read model the slice only shows belongs to another slice, so it is listed on the slice instead of drawn.
function readModelPlacementAnnotations(slice: SliceSyntax): SliceAnnotationDocument[] {
    return (slice.placements ?? [])
        .filter(placement => placement.syntaxKind === 'ReadModel')
        .map(placement => ({ severity: 'information', message: `Shows read model ${placement.name}, declared in another slice.` }));
}

// The slice's own command, else - for an automation - the first command its reactions invoke, shaped by
// its declaration when the model has one.
function commandOf(slice: SliceSyntax, scope: SliceScope, owners: EventOwners): CommandItemDocument | undefined {
    if (slice.commands.length > 0) {
        return toCommand(slice.commands[0], scope, owners.schemas, owners);
    }
    const invoked = slice.reactions.flatMap(reaction => reaction.triggers).flatMap(trigger => trigger.invokes)[0];
    if (invoked === undefined) {
        return undefined;
    }
    const declared: CommandSyntax | undefined = owners.commandNamed(invoked.command);
    return declared === undefined
        ? { id: scope.idOf('command', invoked.command), name: invoked.command, schema: {}, stateSchema: {}, logicDescription: '', rules: [] }
        : toCommand(declared, scope, owners.schemas, owners);
}

function withConstraints(event: EventItemDocument, constraints: readonly EventConstraint[]): EventItemDocument {
    for (const constraint of constraints) {
        const described = { name: constraint.name, message: constraint.message ?? '' };
        const kind = constraint.kind === 'IntervalConstraintSyntax' ? 'noOverlap'
            : constraint.kind === 'UniqueEventConstraintSyntax' ? 'uniqueEventType' : 'unique';
        event = { ...event, constraints: { ...event.constraints, [kind]: described } };
    }
    return event;
}

function queriesOf(slice: SliceSyntax, scope: SliceScope, owners: EventOwners): QueryItemDocument[] {
    return [...slice.queries, ...slice.graphQueries ?? []].map(query => ({
        id: scope.idOf('query', query.name),
        name: query.name,
        ...proseOf(query),
        parameters: [query.by, ...(query.kind === 'QuerySyntax' ? query.byParts ?? [] : []), ...query.filters]
            .filter(parameter => parameter !== null).map(parameter => parameterOf(parameter, owners)),
    }));
}

// A State View shows what its projection builds (including a graph), what its first query returns,
// or the first read model it declares. The graph itself has no row schema.
function readModelOf(slice: SliceSyntax, scope: SliceScope, owners: EventOwners): ReadModelItemDocument | undefined {
    const projection = slice.projections.find(candidate => candidate.readModel !== null);
    const graph = projection === undefined ? slice.graphProjections?.[0]?.graph : undefined;
    if (graph !== undefined) return graphReadModelOf(slice, scope, graph);
    const query = slice.queries[0] ?? slice.graphQueries?.[0];
    const name = projection?.readModel ?? query?.returnType.name ?? slice.readModels[0]?.name;
    if (name === undefined || name.length === 0) {
        return undefined;
    }
    return readModelNamed(slice, scope, owners, name, projection);
}

// The other read models a State View builds or declares, in source order: projections first, then graphs, then declarations.
function additionalReadModelsOf(slice: SliceSyntax, scope: SliceScope, owners: EventOwners, primary: string): ReadModelItemDocument[] {
    const seen = new Set([primary]);
    const isNew = (name: string | null): name is string => name !== null && name.length > 0 && !seen.has(name) && seen.add(name) !== undefined;
    return [
        ...slice.projections.flatMap(projection => isNew(projection.readModel) ? [readModelNamed(slice, scope, owners, projection.readModel, projection)] : []),
        ...(slice.graphProjections ?? []).flatMap(projection => isNew(projection.graph) ? [graphReadModelOf(slice, scope, projection.graph)] : []),
        ...slice.readModels.flatMap(readModel => isNew(readModel.name) ? [readModelNamed(slice, scope, owners, readModel.name)] : []),
    ];
}

function readModelNamed(slice: SliceSyntax, scope: SliceScope, owners: EventOwners, name: string, projection?: ProjectionSyntax): ReadModelItemDocument {
    const declared = slice.readModels.find(readModel => readModel.name === name);
    return {
        id: scope.idOf('readmodel', name),
        name,
        ...proseOf(declared),
        schema: declared !== undefined ? owners.schemas.forProperties(declared.properties)
            : projection !== undefined ? readModelSchemaFromProjection(projection, event => owners.schemaFor(event)) : {},
        materializes: true,
    };
}

function graphReadModelOf(slice: SliceSyntax, scope: SliceScope, name: string): ReadModelItemDocument {
    return {
        id: scope.idOf('readmodel', name),
        name,
        ...proseOf(slice.graphs?.find(graph => graph.name === name)),
        schema: {},
        materializes: true,
    };
}

function parameterOf(parameter: QueryParameterSyntax, owners: EventOwners): { name: string; type: number } {
    const schema = owners.schemas.forType(parameter.type);
    const type = schema.format === 'uuid' ? QueryParameterType.uniqueId
        : schema.format === 'date' || schema.format === 'date-time' ? QueryParameterType.date
            : schema.type === 'integer' || schema.type === 'number' ? QueryParameterType.number
                : schema.type === 'boolean' ? QueryParameterType.boolean
                    : QueryParameterType.text;
    const fields = parameter.matching === undefined ? [] : [...new Set(matchFields(parameter.matching))];
    return { name: fields.length === 0 ? parameter.name : `${parameter.name} ⊃ ${fields.join('|')}`, type };
}

function matchFields(condition: ConditionSyntax): string[] {
    return condition.kind === 'LogicalConditionSyntax' ? [...matchFields(condition.left), ...matchFields(condition.right)] : [condition.left];
}
