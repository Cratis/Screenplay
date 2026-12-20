// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { EventSyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import { ReadsSyntax } from '../Syntax/ReadsSyntax';
import { ReactionTriggerSyntax } from '../Syntax/Reactions';
import { ApplicationSyntax } from '../Syntax/Structure';
import { TriggerDataSyntax } from '../Syntax/TriggerDataSyntax';
import { importNames, viewNames } from './ReferenceNames';
import { ParserContext } from './ParserContext';
import { validateReadsAliases } from './ReadsAliasValidator';

/** An omitted shape leaves trigger values unchecked; an empty shape declares no values. */
export type RegisteredTriggerShapes = ReadonlyMap<string, readonly string[] | null>;

const builtInTriggers: RegisteredTriggerShapes = new Map([['Startup', []], ['Shutdown', []]]);
const primitiveViews = new Set(['Uuid', 'String', 'Int', 'Decimal', 'Bool', 'Date', 'DateTime']);

export function validateReactionTriggers(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices'], context: ParserContext, registered?: RegisteredTriggerShapes): void {
    if (!slices.some(({ slice }) => slice.reactions.length > 0)) return;
    const imports = new Set(importNames(application));
    const commands = new Set([...imports, ...slices.flatMap(({ slice }) => slice.commands.map(command => command.name))]);
    const views = new Set([...imports, ...slices.flatMap(({ slice }) => viewNames(slice))]);
    const shapes = triggerShapes(application, slices, imports, registered);
    for (const { slice } of slices) {
        const triggers = slice.reactions.flatMap(reaction => reaction.triggers);
        for (const trigger of triggers) {
            for (const { command, location } of trigger.invokes) {
                if (!command.includes('.') && !commands.has(command)) {
                    context.warning(DiagnosticCodes.UnknownCommand, `Unknown command '${command}' - declare it with 'command ${command}'`, location);
                }
            }
        }
        for (const trigger of triggers) {
            const { reads = [], data = [] } = dependencySourcesOf(trigger);
            validateReadsAliases(context, reads, { subject: 'Reaction trigger', conflictOwner: 'a value of reaction trigger', names: new Set(data.map(datum => datum.name)) },
                read => validateRead(trigger, read, views, data, context));
            validateValues(trigger, data, shapes, context);
        }
    }
}

function triggerShapes(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices'], imports: ReadonlySet<string>, registered?: RegisteredTriggerShapes) {
    const events = new Map<string, EventSyntax>();
    for (const { slice } of slices) {
        for (const event of eventDeclarations(slice)) {
            const latest = events.get(event.name);
            if (latest === undefined || event.generation > latest.generation) events.set(event.name, event);
        }
    }
    const declared = new Map<string, readonly string[]>();
    for (const trigger of application.declaredTriggers ?? []) {
        if (!declared.has(trigger.name)) declared.set(trigger.name, [...trigger.data.map(property => property.name), ...trigger.untypedValues ?? []]);
    }
    const extensionSystems = new Set((application.systems ?? []).filter(system => system.extension != null).map(system => system.name));
    return (name: string): readonly string[] | null | undefined => {
        const event = events.get(name);
        if (event !== undefined) return event.properties.map(property => property.name);
        if (imports.has(name)) return null;
        const shape = declared.get(name);
        if (shape !== undefined) return shape;
        const parts = name.split('.');
        if (parts.length === 2 && extensionSystems.has(parts[0])) return null;
        return registered?.has(name) === true ? registered.get(name) : builtInTriggers.get(name);
    };
}

function validateRead(trigger: ReactionTriggerSyntax, { readModel, by, location }: ReadsSyntax, views: ReadonlySet<string>, data: readonly TriggerDataSyntax[], context: ParserContext): void {
    if (primitiveViews.has(readModel)) {
        context.warning(DiagnosticCodes.AmbiguousReactionReadsValue, `Reaction trigger reads '${readModel}' as a view; for a trigger value named 'reads', write '@reads ${readModel}'`, location);
    } else if (!views.has(readModel)) {
        context.warning(DiagnosticCodes.UnknownReadModel, `Unknown read model '${readModel}' - no projection in the document produces it`, location);
    }
    if (by === null) return;
    if (trigger.source.kind !== 'NamedTriggerSourceSyntax') {
        context.error(DiagnosticCodes.ClockTriggerReadsKey, `Clock trigger reads '${readModel}' by '${by}', but clock triggers take no values`, location);
    } else if (!data.some(datum => datum.name === by)) {
        context.warning(DiagnosticCodes.UnknownReactionReadsKey, `Reaction trigger reads '${readModel}' by '${by}', which is not one of its values`, location);
    }
}

function validateValues(trigger: ReactionTriggerSyntax, data: readonly TriggerDataSyntax[], shapeOf: (name: string) => readonly string[] | null | undefined, context: ParserContext): void {
    if (trigger.source.kind !== 'NamedTriggerSourceSyntax') {
        for (const { name, location } of data) context.error(DiagnosticCodes.ClockTriggerValue, `Clock triggers take no values; remove '${name}'`, location);
        return;
    }
    const { name, location } = trigger.source;
    const shape = shapeOf(name);
    if (shape === undefined) {
        context.warning(DiagnosticCodes.UnknownTrigger, `Unknown trigger '${name}' - declare it with 'event ${name}' or 'trigger ${name}'`, location);
    } else if (shape !== null) {
        for (const datum of data) {
            if (!shape.includes(datum.name)) context.warning(DiagnosticCodes.UnknownTriggerData, `'${name}' carries no '${datum.name}' - a reaction can only take values the occurrence provides`, datum.location);
        }
    }
}
