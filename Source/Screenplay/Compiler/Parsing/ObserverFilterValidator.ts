// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { CommandStreamSyntax } from '../Syntax/CommandStreamSyntax';
import { EventSyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { EventSourceCatalog, EventSourceResolutionKind } from '../Syntax/EventSourceCatalog';
import { EventVisibility } from '../Syntax/EventVisibility';
import { ObserverFilterSyntax } from '../Syntax/ObserverFilterSyntax';
import { ReactionTriggerSyntax } from '../Syntax/Reactions';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

export function validateObserverFilters(application: ApplicationSyntax, context: ParserContext, resolver: AuthoringProductionResolver): void {
    const catalog = new EventSourceCatalog(application);
    const declarations = new RefusalDeclarations(application, resolver);
    let producers: ProducerIndex | undefined;
    const index = (): ProducerIndex => producers ??= indexProducers(declarations);
    const resolve = (filter: ObserverFilterSyntax): boolean => {
        const resolution = catalog.resolve(filter.eventSource, filter.stream ?? undefined);
        if (resolution.kind === EventSourceResolutionKind.Unique) return true;
        context.error(DiagnosticCodes.InvalidObserverFilter, 'An observer filter must name one physical event source and, when supplied, one stream belonging to it.', filter.location);
        return false;
    };
    for (const { slice } of resolver.slices) {
        for (const reaction of slice.reactions) {
            if (reaction.from == null || !resolve(reaction.from)) continue;
            const reactionScope = { slice, filter: reaction.from };
            for (const trigger of reaction.triggers) validateReactionTrigger(trigger, reactionScope, declarations, index, context);
        }
        for (const reducer of dependencySourcesOf(slice).reducers ?? []) {
            if (reducer.from == null || !resolve(reducer.from)) continue;
            for (const rule of reducer.rules) {
                const event = declarations.event(rule.event, slice);
                if (event !== null) warnIfExcluded(reducer.from, event, index, context);
            }
        }
    }
}

function validateReactionTrigger(trigger: ReactionTriggerSyntax, scope: { slice: SliceSyntax; filter: ObserverFilterSyntax }, declarations: RefusalDeclarations, index: () => ProducerIndex, context: ParserContext): void {
    if (trigger.source.kind !== 'NamedTriggerSourceSyntax' || declarations.productions.resolve(trigger.source.name, scope.slice).declaration?.node.kind !== 'EventSyntax') {
        context.error(DiagnosticCodes.InvalidObserverFilter, "A filtered reaction requires only 'when <Event>' triggers on declared events.", trigger.location);
        return;
    }
    const event = declarations.event(trigger.source.name, scope.slice);
    if (event !== null) warnIfExcluded(scope.filter, event, index, context);
}

function reactionProductions(trigger: ReactionTriggerSyntax) {
    return [
        ...trigger.produces,
        ...trigger.invokes.flatMap(invocation => (invocation.onRefused ?? []).flatMap(branch => branch.produces)),
        ...trigger.invokes.flatMap(invocation => (invocation.branches ?? []).flatMap(branch => branch.produces)),
    ];
}

interface ProducerIndex {
    readonly hasHandler: boolean;
    readonly routesByEvent: Map<EventSyntax, (CommandStreamSyntax | null)[]>;
}

// Every statically known producer route of every event, collected in one pass over the slices. Only the existence of a
// route and whether any matches a filter are read, so the order of the routes does not matter.
function indexProducers(declarations: RefusalDeclarations): ProducerIndex {
    const routesByEvent = new Map<EventSyntax, (CommandStreamSyntax | null)[]>();
    let hasHandler = false;
    const add = (event: EventSyntax | null, route: CommandStreamSyntax | null): void => {
        if (event === null) return;
        const routes = routesByEvent.get(event);
        if (routes === undefined) routesByEvent.set(event, [route]);
        else routes.push(route);
    };
    for (const { slice } of declarations.slices) {
        const resolve = (name: string) => declarations.event(name, slice);
        for (const command of slice.commands) {
            if (command.handler != null) hasHandler = true;
            for (const produced of command.produces) add(resolve(produced.event), produced.stream ?? command.stream ?? null);
        }
        for (const reaction of slice.reactions) {
            for (const trigger of reaction.triggers) {
                for (const produced of reactionProductions(trigger)) add(resolve(produced.event), null);
            }
        }
        for (const capture of slice.captures) {
            const appends = [...capture.appends, ...capture.children.flatMap(child => child.appends), ...capture.nested.flatMap(nested => nested.appends)];
            for (const append of appends) add(resolve(append.event), null);
        }
        const targets = [
            ...slice.projections.map(projection => projection.readModel ?? projection.name),
            ...(dependencySourcesOf(slice).reducers ?? []).map(reducer => reducer.readModel),
        ];
        for (const target of targets) {
            const event = resolve(target);
            if (event !== null && event.visibility === EventVisibility.Public) add(event, null);
        }
    }
    return { hasHandler, routesByEvent };
}

function matchesFilter(route: CommandStreamSyntax | null, filter: ObserverFilterSyntax): boolean {
    if (route === null || route.eventSource !== filter.eventSource) return false;
    return filter.stream == null || route.stream === filter.stream;
}

function warnIfExcluded(filter: ObserverFilterSyntax, event: EventSyntax, index: () => ProducerIndex, context: ParserContext): void {
    if (event.origin != null) return;
    const producers = index();
    if (producers.hasHandler) return;
    const routes = producers.routesByEvent.get(event) ?? [];
    if (routes.length > 0 && !routes.some(route => matchesFilter(route, filter))) {
        context.warning(DiagnosticCodes.ObserverFilterExcludesEveryProducer, `The observer filter excludes every statically known producer of '${event.name}'.`, filter.location);
    }
}
