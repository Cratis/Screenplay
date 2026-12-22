// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { CommandSyntax } from '../Syntax/Commands';
import { EventSyntax, PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { EventSourceCatalog } from '../Syntax/EventSourceCatalog';
import { EventSourceResolutionKind } from '../Syntax/EventSources';
import { ProducesSyntax } from '../Syntax/Reactions';
import { SpecificationSyntax } from '../Syntax/Specifications';
import { commandDestinationType } from './CommandDestinationTypes';
import { ExpressionSyntax, PropertyMappingSyntax } from '../Syntax/Expressions';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';
import { compatibleValue } from './ResponseValidator';
import { foldedSources } from './FoldedEventSources';
import { specificationExamples } from './SpecificationCommandExamples';
import { projectedEventSourceIdentity } from './ProjectedEventSourceIdentity';
import { primitiveTypeNamesIn } from './PrimitiveNames';

// Stable selectors let RefusalDeclarations index each declaration kind once instead of once per lookup.
const commandsOf = (slice: SliceSyntax) => slice.commands;
const readModelsOf = (slice: SliceSyntax) => slice.readModels;
const queriesOf = (slice: SliceSyntax) => slice.queries;

export function validateSpecificationCases(application: ApplicationSyntax, context: ParserContext, standaloneSpecifications?: readonly SpecificationSyntax[]): void {
    const resolver = context.productions(application);
    const declarations = new RefusalDeclarations(application, resolver);
    let catalog: EventSourceCatalog | undefined;
    const examples = specificationExamples(application), destinationType = eventDestinationTypes(application, declarations, resolver);
    const primitives = new Set(primitiveTypeNamesIn(application));
    const knownType = (name: string) => primitives.has(name) || declarations.concepts.has(name) || declarations.types.has(name);
    const composites = new Map([...declarations.types].map(([name, type]) => [name, new Map(type.properties.map(property => [property.name, property]))]));
    const owners = standaloneSpecifications === undefined ? declarations.slices : [{ scope: [], slice: {
        kind: 'SliceSyntax' as const, type: 'StateChange' as const, name: '', description: null, location: application.location,
        events: [], commands: [], queries: [], projections: [], captures: [], reactions: [], constraints: [], readModels: [], screens: [], specifications: standaloneSpecifications,
    } }];
    for (const { slice, scope } of owners) {
        const names = new Map<string, number>();
        for (const specification of slice.specifications) {
            const expandedNames = (specification.cases?.length ?? 0) === 0 ? [specification.name] : specification.cases!.map(row => `${specification.name}_${row.name}`);
            for (const name of expandedNames) names.set(name, (names.get(name) ?? 0) + 1);
            if ((specification.cases?.length ?? 0) > 0) names.set(specification.name, (names.get(specification.name) ?? 0) + 1);
        }
        for (const specification of slice.specifications) {
            for (const row of specification.cases ?? []) {
                if ((names.get(`${specification.name}_${row.name}`) ?? 0) > 1) context.error(DiagnosticCodes.SpecificationCaseNameCollision, `Case '${row.name}' derives specification '${specification.name}_${row.name}', which collides in this ${standaloneSpecifications === undefined ? 'slice' : 'document'}.`, row.location);
            }
            for (const parameter of specification.parameters ?? []) {
                if (standaloneSpecifications === undefined && !knownType(parameter.type.name)) context.error(DiagnosticCodes.IncompatibleSpecificationParameterType, `Parameter '${parameter.name}' has unknown type '${parameter.type.name}'.`, parameter.type.location);
                for (const row of specification.cases ?? []) {
                    for (const assignment of row.values.filter(value => value.property === parameter.name)) {
                        if (!compatibleValue(assignment.source, parameter.type, declarations.concepts, composites, primitives)) context.error(DiagnosticCodes.InvalidSpecificationCaseValue, `Case '${row.name}' parameter '${parameter.name}' requires a concrete value of type '${parameter.type.name}'.`, assignment.source.location, { ...diagnosticText('case', row.name), ...diagnosticText('parameter', parameter.name), ...diagnosticText('type', parameter.type.name) });
                    }
                }
            }
            const check = (expression: ExpressionSyntax | null, target: TypeRefSyntax | undefined, property: string) => {
                if (expression?.kind !== 'CaseValueExpressionSyntax' || target === undefined) return;
                const parameter = specification.parameters?.find(parameter => parameter.name === expression.parameter);
                if (parameter === undefined) return;
                if (parameter.type.isOptional && !target.isOptional) context.error(DiagnosticCodes.OptionalSpecificationParameterTarget, `Optional parameter '${parameter.name}' cannot supply required target '${property}'.`, expression.location);
                if (standaloneSpecifications !== undefined && (!knownType(parameter.type.name) || !knownType(target.name))) return;
                const sourceConcept = declarations.concepts.get(parameter.type.name);
                const targetConcept = declarations.concepts.get(target.name);
                const compatible = parameter.type.name === target.name || sourceConcept?.type !== 'Enum' && sourceConcept?.type === target.name || targetConcept?.type !== 'Enum' && targetConcept?.type === parameter.type.name;
                if (!compatible || parameter.type.isCollection !== target.isCollection) context.error(DiagnosticCodes.IncompatibleSpecificationParameterType, `Parameter '${parameter.name}' type '${parameter.type.name}' is incompatible with target '${property}' type '${target.name}'.`, expression.location);
            };
            const assignments = (values: readonly PropertyMappingSyntax[], properties: readonly PropertySyntax[] | null) => {
                for (const value of values) check(value.source, declarations.property(properties, value.property)?.type, value.property);
            };
            const command = examples.command(specification.when, scope);
            if (command !== null) {
                const properties = declarations.resolve(command.commandType, slice, commandsOf)?.node.properties ?? null;
                assignments(command.values, properties);
                assignments(command.generatedValues ?? [], properties);
                check(command.for, properties?.find(property => property.isIdentifier)?.type, 'for');
            }
            if (command !== null && specification.thenReturns != null) {
                const declaration = declarations.resolve(command.commandType, slice, commandsOf)?.node;
                const response = declaration?.response;
                if (specification.thenReturns.kind === 'ScalarSpecificationReturnSyntax' && response?.kind === 'ScalarCommandResponseSyntax') check(specification.thenReturns.value, declaration?.properties.find(property => property.name === response.source.property)?.type, 'value');
                if (specification.thenReturns.kind === 'RecordSpecificationReturnSyntax' && response?.kind === 'RecordCommandResponseSyntax') {
                    for (const value of specification.thenReturns.fields) {
                        const field = response.fields.find(field => field.name === value.property);
                        check(value.source, field?.type ?? declaration?.properties.find(property => property.name === field?.source.property)?.type, value.property);
                    }
                }
            }
            for (const authored of [...specification.given, ...specification.thenEvents, ...(specification.whenAppended === null ? [] : [specification.whenAppended])]) {
                const event = examples.eventStep(authored, 'given', scope).effective as typeof authored;
                assignments(event.values, declarations.event(event.eventType, slice)?.properties ?? null);
                const route = event.stream == null ? null : (catalog ??= new EventSourceCatalog(application)).resolve(event.stream.eventSource, event.stream.stream);
                const source = route?.kind === EventSourceResolutionKind.Unique ? route.sources[0] : undefined;
                const stream = route?.kind === EventSourceResolutionKind.Unique ? route.streams[0] : undefined;
                check(event.for, event.stream != null && source === undefined ? undefined : source?.identifier ?? destinationType(event.eventType, slice), 'for');
                if (event.stream?.streamId != null) check(event.stream.streamId.source, stream?.streamId ?? undefined, 'streamId');
                for (const part of event.stream?.streamIdParts ?? []) check(part.source, stream?.streamIdParts.find(declaration => declaration.name === part.property)?.type, part.property);
            }
            for (const authored of [...specification.givenReadModels, ...specification.thenReadModels]) {
                const model = examples.readModel(authored, scope);
                assignments(model.properties, declarations.resolve(model.name, slice, readModelsOf)?.node.properties ?? null);
            }
            if (specification.whenTrigger != null) {
                const trigger = (application.declaredTriggers ?? []).find(trigger => trigger.name === specification.whenTrigger!.trigger);
                for (const value of specification.whenTrigger.values) check(value.source, trigger?.data.find(property => property.name === value.property)?.type, value.property);
            }
            for (const error of specification.thenErrors) check(error.caseValue ?? null, { kind: 'TypeRefSyntax', name: 'String', isOptional: false, isCollection: false, location: error.location }, 'message');
            for (const absent of specification.thenAbsentReadModels ?? []) {
                const model = declarations.resolve(absent.name, slice, readModelsOf)?.node;
                const keyed = declarations.slices.flatMap(({ slice: owner }) => owner.queries.filter(query => query.by !== null && declarations.resolve(query.returnType.name, owner, readModelsOf)?.node === model));
                check(absent.key, model !== undefined && keyed.length === 1 ? keyed[0].by!.type : undefined, 'for');
            }
            for (const query of [...(specification.thenQueries ?? []), ...(specification.whenQuery === null ? [] : [specification.whenQuery])]) {
                const declaration = declarations.resolve(query.query, slice, queriesOf);
                const parameters = declaration === null ? [] : [...(declaration.node.by === null ? [] : [declaration.node.by]), ...declaration.node.filters].map(parameter => ({ ...parameter, kind: 'PropertySyntax' as const, isIdentifier: false }));
                assignments(query.arguments, parameters);
                const properties = declaration === null ? null : declarations.resolve(declaration.node.returnType.name, declaration.slice, readModelsOf)?.node.properties ?? null;
                const results = query.kind === 'SpecificationQuerySyntax' ? query.results : specification.thenResults;
                for (const result of results) assignments(result.properties, properties);
            }
        }
    }
}

function uniqueDestinationType(types: readonly TypeRefSyntax[]): TypeRefSyntax | undefined {
    const distinct = new Map(types.map(type => [JSON.stringify([type.name, type.isOptional, type.isCollection]), type]));
    return distinct.size === 1 ? [...distinct.values()][0] : undefined;
}

// Memoized per validation pass by declaring slice and resolved event; unresolved and ambiguous (undefined) results are cached too.
function eventDestinationTypes(application: ApplicationSyntax, declarations: RefusalDeclarations, resolver: AuthoringProductionResolver): (reference: string, local: SliceSyntax) => TypeRefSyntax | undefined {
    const memo = new Map<SliceSyntax, Map<EventSyntax, TypeRefSyntax | undefined>>();
    let resolve: ReturnType<typeof producedDestinationTypes> | undefined;
    return (reference, local) => {
        const event = declarations.event(reference, local);
        if (event === null) return undefined;
        let events = memo.get(local);
        if (events === undefined) memo.set(local, events = new Map());
        if (!events.has(event)) events.set(event, (resolve ??= producedDestinationTypes(application, declarations, resolver))(event, local));
        return events.get(event);
    };
}

function commandProducers(declarations: RefusalDeclarations, resolver: AuthoringProductionResolver) {
    const byEvent = new Map<EventSyntax, { command: CommandSyntax; produced: ProducesSyntax; slice: SliceSyntax }[]>();
    for (const { slice } of declarations.slices) for (const command of slice.commands) for (const produced of command.produces) {
        if (!resolver.isEventProduction(produced, slice)) continue;
        const event = declarations.event(produced.event, slice);
        if (event === null) continue;
        const producers = byEvent.get(event) ?? [];
        producers.push({ command, produced, slice });
        byEvent.set(event, producers);
    }
    return byEvent;
}

function reactionProducers(declarations: RefusalDeclarations) {
    const bySlice = new Map<SliceSyntax, Map<EventSyntax, { sourceName?: string; source: EventSyntax | null; produced: ProducesSyntax }[]>>();
    for (const { slice } of declarations.slices) {
        const byEvent = new Map<EventSyntax, { sourceName?: string; source: EventSyntax | null; produced: ProducesSyntax }[]>();
        for (const reaction of slice.reactions) for (const trigger of reaction.triggers) {
            const sourceName = trigger.source.kind === 'NamedTriggerSourceSyntax' ? trigger.source.name : undefined;
            const source = sourceName === undefined ? null : declarations.event(sourceName, slice);
            for (const produced of trigger.produces) {
                const event = declarations.event(produced.event, slice);
                if (event === null) continue;
                const producers = byEvent.get(event) ?? [];
                producers.push({ sourceName, source, produced });
                byEvent.set(event, producers);
            }
        }
        if (byEvent.size > 0) bySlice.set(slice, byEvent);
    }
    return bySlice;
}

function producedDestinationTypes(application: ApplicationSyntax, declarations: RefusalDeclarations, resolver: AuthoringProductionResolver): (event: EventSyntax, local: SliceSyntax) => TypeRefSyntax | undefined {
    const commands = commandProducers(declarations, resolver);
    let reactions: ReturnType<typeof reactionProducers> | undefined;
    const commandTypes = (event: EventSyntax, local?: SliceSyntax): TypeRefSyntax[] => {
        const types: TypeRefSyntax[] = [];
        for (const { command, produced, slice } of commands.get(event) ?? []) {
            if (local !== undefined && slice !== local) continue;
            const type = commandDestinationType(command, produced, application, { resolver, slice });
            if (type !== null) types.push(type);
        }
        return types;
    };
    const producerTypes = (event: EventSyntax, visited: Set<EventSyntax>): TypeRefSyntax[] => {
        if (visited.has(event)) return [];
        visited.add(event);
        const types = commandTypes(event);
        const bySlice = reactions ??= reactionProducers(declarations);
        // Reactions, captures and folded sources must still be considered together in slice order.
        for (const { slice } of declarations.slices) {
            for (const { sourceName, source, produced } of bySlice.get(slice)?.get(event) ?? []) {
                if (produced.for?.kind === 'PathExpressionSyntax') {
                    const path = produced.for.path;
                    const type = declarations.property(source?.properties ?? null, path)?.type ?? (sourceName === undefined ? undefined
                        : (application.declaredTriggers ?? []).find(declared => declared.name === sourceName)?.data.find(property => property.name === path)?.type);
                    if (type !== undefined) types.push(type);
                } else if (produced.for?.kind === 'LiteralExpressionSyntax') types.push({ kind: 'TypeRefSyntax', name: 'String', isOptional: false, isCollection: false, location: produced.location });
                else if (produced.for === null && source !== null) types.push(...producerTypes(source, visited));
            }
            if (slice.captures.flatMap(capture => [...capture.appends, ...capture.children.flatMap(child => child.appends), ...capture.nested.flatMap(nested => nested.appends)]).some(append => declarations.event(append.event, slice) === event))
                types.push(uniqueDestinationType(commandTypes(event)) ?? { kind: 'TypeRefSyntax', name: 'String', isOptional: false, isCollection: false, location: event.location });
            types.push(...foldedSources(declarations, slice, event).flatMap(source => producerTypes(source, visited)));
        }
        return types;
    };
    return (event, local) => uniqueDestinationType(commandTypes(event, local)) ?? uniqueDestinationType(commandTypes(event)) ?? uniqueDestinationType(producerTypes(event, new Set())) ?? projectedEventSourceIdentity(event, declarations);
}
