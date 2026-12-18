// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { EventSyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import { ReactionTriggerSyntax } from '../Syntax/Reactions';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

const primitives = new Set(['Uuid', 'String', 'Int', 'Decimal', 'Bool', 'Date', 'DateTime']);
const hostTriggers = new Set(['Startup', 'Shutdown']);
const noValues: ReadonlySet<string> = new Set();

// Undefined means unknown trigger; null means its payload shape is opaque.
type TriggerValues = (name: string) => ReadonlySet<string> | null | undefined;

/** Checks reaction references against the complete declaration inventory, without inferring opaque trigger shapes. */
export function validateReactionReferences(declarations: RefusalDeclarations, context: ParserContext, registeredTriggers?: ReadonlySet<string>): void {
    const { application, slices } = declarations;
    const triggers = slices.flatMap(({ slice }) => slice.reactions.flatMap(reaction => reaction.triggers));
    if (triggers.length === 0) return;

    const imports = new Set(application.imports.map(imported => imported.qualifiedName.split('.').at(-1)!));
    const commands = new Set([...imports, ...slices.flatMap(({ slice }) => slice.commands.map(command => command.name))]);
    const availableValues = resolveTriggerValues(declarations, imports, registeredTriggers);
    for (const trigger of triggers) {
        validateReadReferences(trigger, context);
        validateTriggerValues(trigger, availableValues, context);
        for (const { command, location } of trigger.invokes.filter(invocation => !invocation.command.includes('.') && !commands.has(invocation.command))) {
            context.warning(DiagnosticCodes.UnknownCommand, `Unknown command '${command}' - declare it with 'command ${command}'`, location);
        }
    }
}

function resolveTriggerValues(declarations: RefusalDeclarations, imports: ReadonlySet<string>, registeredTriggers?: ReadonlySet<string>): TriggerValues {
    const { application } = declarations;
    const events = latestEvents(declarations);
    const declared = new Map<string, ReadonlySet<string>>();
    for (const trigger of application.declaredTriggers ?? []) {
        if (!declared.has(trigger.name)) declared.set(trigger.name, new Set([...(trigger.untypedValues ?? []), ...trigger.data.map(datum => datum.name)]));
    }
    const extensionSystems = new Set((application.systems ?? []).filter(system => system.extension !== undefined).map(system => system.name));
    return name => {
        // An event with a known declaration wins; an import without one still shadows the trigger.
        const event = events.get(name);
        if (event !== undefined) return new Set(event.properties.map(property => property.name));
        if (imports.has(name)) return null;
        const values = declared.get(name);
        if (values !== undefined) return values;
        if (isExtensionTrigger(name, extensionSystems) || registeredTriggers?.has(name)) return null;
        return hostTriggers.has(name) ? noValues : undefined;
    };
}

function latestEvents({ slices }: RefusalDeclarations): ReadonlyMap<string, EventSyntax> {
    const events = new Map<string, EventSyntax>();
    for (const event of slices.flatMap(({ slice }) => eventDeclarations(slice))) {
        const previous = events.get(event.name);
        if (previous === undefined || event.generation > previous.generation) events.set(event.name, event);
    }
    return events;
}

function validateTriggerValues(trigger: ReactionTriggerSyntax, availableValues: TriggerValues, context: ParserContext): void {
    const { source } = trigger;
    const data = dependencySourcesOf(trigger).data ?? [];
    if (source.kind !== 'NamedTriggerSourceSyntax') {
        for (const datum of data) context.error(DiagnosticCodes.ClockTriggerValue, `Clock triggers take no values; remove '${datum.name}'`, datum.location);
        return;
    }
    const { name } = source;
    const available = availableValues(name);
    if (available === undefined) {
        context.warning(DiagnosticCodes.UnknownTrigger, `Unknown trigger '${name}' - declare it with 'event ${name}' or 'trigger ${name}'`, source.location);
        return;
    }
    if (available === null) return;
    for (const datum of data.filter(value => !available.has(value.name))) {
        context.warning(DiagnosticCodes.UnknownTriggerData, `'${name}' carries no '${datum.name}' - a reaction can only take values the occurrence provides`, datum.location);
    }
}

function isExtensionTrigger(name: string, extensionSystems: ReadonlySet<string>): boolean {
    const parts = name.split('.');
    return parts.length === 2 && extensionSystems.has(parts[0]);
}

function validateReadReferences(trigger: ReactionTriggerSyntax, context: ParserContext): void {
    const { reads = [], data = [] } = dependencySourcesOf(trigger);
    const values = new Set(data.map(datum => datum.name));
    for (const { readModel, by, location } of reads) {
        if (primitives.has(readModel)) {
            context.warning(DiagnosticCodes.AmbiguousReactionReadsValue, `Reaction trigger reads '${readModel}' as a view; for a trigger value named 'reads', write '@reads ${readModel}'`, location);
        }
        if (by === null) continue;
        if (trigger.source.kind !== 'NamedTriggerSourceSyntax') {
            context.error(DiagnosticCodes.ClockTriggerReadsKey, `Clock trigger reads '${readModel}' by '${by}', but clock triggers take no values`, location);
        } else if (!values.has(by)) {
            context.warning(DiagnosticCodes.UnknownReactionReadsKey, `Reaction trigger reads '${readModel}' by '${by}', which is not one of its values`, location);
        }
    }
}
