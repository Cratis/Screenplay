// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { AuthoringProductionResolver, eventDeclarations, CommandSyntax, EventSourceSyntax, EventSyntax, FeatureSyntax, ModuleSyntax, SliceSyntax, SystemSyntax } from '@cratis/screenplay-compiler';
import { JsonSchemaObject } from '../Document/EventModelDocument';
import { SchemaSynthesizer } from '../Schemas/SchemaSynthesizer';
import { SliceScope } from './SliceScope';

interface DeclaredQuery {
    readonly id: string;
    readonly scope: readonly string[];
    readonly resultName: string;
}

interface Owned {
    readonly id: string;
    readonly schema: JsonSchemaObject;
}

// Which slice produces each event, where each command is declared and which slice declares each query. State Change slices own the events they declare, so a slice consuming one
// elsewhere points back at it and carries its shape - as Studio's ScreenplayEventOwners does. Names compare
// without regard to case, and the first producer of a name wins.
export class EventOwners {
    readonly #owned = new Map<string, Owned>();
    readonly #commands = new Map<string, CommandSyntax>();
    readonly #queries = new Map<string, DeclaredQuery[]>();

    constructor(modules: readonly ModuleSyntax[], readonly schemas: SchemaSynthesizer, readonly productions?: AuthoringProductionResolver, readonly systems: readonly SystemSyntax[] = [], readonly eventSources: readonly EventSourceSyntax[] = []) {
        for (const module of modules) {
            for (const feature of module.features) {
                this.#register(SliceScope.module(module.name).feature(feature.name), feature, [module.name, feature.name]);
            }
        }
    }

    idFor(name: string): string | undefined {
        return this.#owned.get(name.toLowerCase())?.id;
    }

    schemaFor(name: string): JsonSchemaObject {
        return this.#owned.get(name.toLowerCase())?.schema ?? {};
    }

    // The text in front of the key of a stream's id. A stream that is not declared exactly once has none to show.
    streamIdPrefixOf(eventSource: string, stream: string): string | undefined {
        const streams = this.eventSources.filter(source => source.name === eventSource).flatMap(source => source.streams).filter(declared => declared.name === stream);
        return streams.length === 1 ? streams[0].prefix : undefined;
    }

    // The declaration of a command a slice does not declare itself, such as one an automation invokes.
    commandNamed(name: string): CommandSyntax | undefined {
        return this.#commands.get(name.toLowerCase());
    }

    // The query card a reference names, seen from the slice at 'from' (module, features, slice). It resolves
    // as the compiler does: a qualified name by its trailing scope, otherwise the slice's own query first, then the
    // enclosing feature, module and document. A name that resolves to none or more than one declaration has no card.
    queryFor(reference: string, from: readonly string[]): DeclaredQuery | undefined {
        const parts = reference.split('.');
        const named = this.#queries.get(parts.at(-1)!) ?? [];
        const qualifiers = parts.slice(0, -1);
        const matches = qualifiers.length > 0
            ? named.filter(query => qualifiers.length <= query.scope.length && qualifiers.every((part, index) => query.scope[query.scope.length - qualifiers.length + index] === part))
            : visibleFrom(named, from);
        return matches.length === 1 ? matches[0] : undefined;
    }

    #register(scope: SliceScope, feature: FeatureSyntax, path: readonly string[]): void {
        for (const slice of feature.slices) {
            for (const query of [...slice.queries, ...slice.graphQueries ?? []]) {
                const declared = this.#queries.get(query.name) ?? [];
                declared.push({ id: scope.slice(slice.name).idOf('query', query.name), scope: [...path, slice.name], resultName: query.returnType.name });
                this.#queries.set(query.name, declared);
            }
        }
        feature.slices.flatMap(slice => slice.commands)
            .filter(command => !this.#commands.has(command.name.toLowerCase()))
            .forEach(command => this.#commands.set(command.name.toLowerCase(), command));
        feature.slices.filter(slice => slice.type === 'StateChange').forEach(slice => this.#own(scope.slice(slice.name), slice));
        feature.features.forEach(child => this.#register(scope.feature(child.name), child, [...path, child.name]));
    }

    #own(scope: SliceScope, slice: SliceSyntax): void {
        eventDeclarations(slice).filter(event => event.name.trim().length > 0)
            .forEach((event: EventSyntax) => {
                const owned = { id: scope.idOf('event', event.name), schema: this.schemas.forProperties(event.properties) };
                const name = event.name.toLowerCase();
                if (!this.#owned.has(name)) this.#owned.set(name, owned);
                // Effective examples name their underlying declaration by its full scope.
                this.#owned.set(`${scope.path.replace(/[/#]/g, '.')}.${event.name}`.toLowerCase(), owned);
            });
    }
}

function visibleFrom(named: readonly DeclaredQuery[], from: readonly string[]): readonly DeclaredQuery[] {
    for (let depth = from.length; depth >= 0; depth--) {
        const visible = named.filter(query => depth <= query.scope.length && from.slice(0, depth).every((part, index) => query.scope[index] === part));
        if (visible.length > 0) return visible;
    }
    return [];
}
