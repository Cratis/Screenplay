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
            for (const trigger of reaction.triggers) validateReactionTrigger(trigger, reactionScope, declarations, context);
        }
        for (const reducer of dependencySourcesOf(slice).reducers ?? []) {
            if (reducer.from == null || !resolve(reducer.from)) continue;
            for (const rule of reducer.rules) {
                const event = declarations.event(rule.event, slice);
                if (event !== null) warnIfExcluded(reducer.from, event, declarations, context);
            }
        }
    }
}

function validateReactionTrigger(trigger: ReactionTriggerSyntax, scope: { slice: SliceSyntax; filter: ObserverFilterSyntax }, declarations: RefusalDeclarations, context: ParserContext): void {
    if (trigger.source.kind !== 'NamedTriggerSourceSyntax' || declarations.productions.resolve(trigger.source.name, scope.slice).declaration?.node.kind !== 'EventSyntax') {
        context.error(DiagnosticCodes.InvalidObserverFilter, "A filtered reaction requires only 'when <Event>' triggers on declared events.", trigger.location);
        return;
    }
    const event = declarations.event(trigger.source.name, scope.slice);
    if (event !== null) warnIfExcluded(scope.filter, event, declarations, context);
}

function reactionProductions(trigger: ReactionTriggerSyntax) {
    return [
        ...trigger.produces,
        ...trigger.invokes.flatMap(invocation => (invocation.onRefused ?? []).flatMap(branch => branch.produces)),
        ...trigger.invokes.flatMap(invocation => (invocation.branches ?? []).flatMap(branch => branch.produces)),
    ];
}

function hasEventTarget(slice: SliceSyntax, resolvesToEvent: (name: string) => boolean): boolean {
    return slice.projections.some(projection => resolvesToEvent(projection.readModel ?? projection.name)) ||
        (dependencySourcesOf(slice).reducers ?? []).some(reducer => resolvesToEvent(reducer.readModel));
}

function hasUnroutedProducer(slice: SliceSyntax, event: EventSyntax, resolvesToEvent: (name: string) => boolean): boolean {
    if (event.visibility === EventVisibility.Public && hasEventTarget(slice, resolvesToEvent)) return true;
    return hasReactionProducer(slice, resolvesToEvent) || hasCaptureProducer(slice, resolvesToEvent);
}

function hasReactionProducer(slice: SliceSyntax, resolvesToEvent: (name: string) => boolean): boolean {
    return slice.reactions.some(reaction => reaction.triggers.some(trigger => reactionProductions(trigger).some(produced => resolvesToEvent(produced.event))));
}

function hasCaptureProducer(slice: SliceSyntax, resolvesToEvent: (name: string) => boolean): boolean {
    return slice.captures.some(capture => {
        const appends = [...capture.appends, ...capture.children.flatMap(child => child.appends), ...capture.nested.flatMap(nested => nested.appends)];
        return appends.some(append => resolvesToEvent(append.event));
    });
}

function producerRoutes(event: EventSyntax, declarations: RefusalDeclarations): (CommandStreamSyntax | null)[] {
    return declarations.slices.flatMap(({ slice }) => {
        const resolvesToEvent = (name: string) => declarations.event(name, slice) === event;
        const routes = slice.commands.flatMap(command => command.produces.filter(produced => resolvesToEvent(produced.event))
            .map(produced => produced.stream ?? command.stream ?? null));
        if (hasUnroutedProducer(slice, event, resolvesToEvent)) routes.push(null);
        return routes;
    });
}

function matchesFilter(route: CommandStreamSyntax | null, filter: ObserverFilterSyntax): boolean {
    if (route === null || route.eventSource !== filter.eventSource) return false;
    return filter.stream == null || route.stream === filter.stream;
}

function warnIfExcluded(filter: ObserverFilterSyntax, event: EventSyntax, declarations: RefusalDeclarations, context: ParserContext): void {
    if (event.origin != null || declarations.slices.some(({ slice }) => slice.commands.some(command => command.handler != null))) return;
    const routes = producerRoutes(event, declarations);
    if (routes.length > 0 && !routes.some(route => matchesFilter(route, filter))) {
        context.warning(DiagnosticCodes.ObserverFilterExcludesEveryProducer, `The observer filter excludes every statically known producer of '${event.name}'.`, filter.location);
    }
}
