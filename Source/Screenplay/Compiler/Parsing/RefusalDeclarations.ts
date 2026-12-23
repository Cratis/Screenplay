// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { uniqueByName } from './ResponseValidator';
import { primitiveTypeNamesIn } from './PrimitiveNames';


// The scoped declaration facts used by the C# refusal and redelivery consistency validators.
export class RefusalDeclarations {
    readonly slices: AuthoringProductionResolver['slices'];
    readonly types;
    readonly concepts;
    private readonly events;
    private readonly scopes: Map<SliceSyntax, readonly string[]>;
    private readonly indexes = new WeakMap<(slice: SliceSyntax) => readonly { readonly name: string }[], Map<string, { node: { readonly name: string }; slice: SliceSyntax; scope: readonly string[] }[]>>();
    private readonly resolvedEvents = new Map<SliceSyntax, Map<string, ReturnType<typeof eventDeclarations>[number] | null>>();
    private readonly eventsOf = (slice: SliceSyntax) => this.events.get(slice) ?? [];
    private readonly knownTypes: Set<string>;
    private readonly scalarTypes: Set<string>;

    constructor(readonly application: ApplicationSyntax, readonly productions = new AuthoringProductionResolver(application)) {
        this.slices = productions.slices;
        this.scopes = new Map(this.slices.map(entry => [entry.slice, entry.scope]));
        this.types = uniqueByName(application.types);
        this.concepts = uniqueByName(application.concepts);
        const primitives = primitiveTypeNamesIn(application);
        this.knownTypes = new Set([...primitives, ...application.types.map(type => type.name), ...application.concepts.map(concept => concept.name)]);
        this.scalarTypes = new Set([...primitives, ...application.concepts.filter(concept => !application.types.some(type => type.name === concept.name)).map(concept => concept.name)]);
        this.events = new Map(this.slices.map(({ slice }) => {
            const latest = new Map<string, ReturnType<typeof eventDeclarations>[number]>();
            for (const event of eventDeclarations(slice)) {
                if (!latest.has(event.name) || latest.get(event.name)!.generation < event.generation) latest.set(event.name, event);
            }
            return [slice, [...latest.values()]];
        }));
    }

    shapeProperties(type: TypeRefSyntax): readonly PropertySyntax[] | null {
        return this.application.shapes?.find(shape => shape.name === type.name)?.properties ?? null;
    }

    scopeOf(slice: SliceSyntax): readonly string[] {
        return this.scopes.get(slice) ?? [];
    }

    resolve<T extends { readonly name: string }>(name: string, from: SliceSyntax | undefined, select: (slice: SliceSyntax) => readonly T[]): { node: T; slice: SliceSyntax } | null {
        const scope = (from === undefined ? undefined : this.scopes.get(from)) ?? [];
        return this.resolveInScope(name, scope, select);
    }

    resolveInScope<T extends { readonly name: string }>(name: string, scope: readonly string[], select: (slice: SliceSyntax) => readonly T[]): { node: T; slice: SliceSyntax } | null {
        const matches = this.matchesInScope(name, scope, select);
        return matches.length === 1 ? matches[0] : null;
    }

    // Every declaration a reference could mean from the scope: none when it is unknown, more than one when it is ambiguous.
    matchesInScope<T extends { readonly name: string }>(name: string, scope: readonly string[], select: (slice: SliceSyntax) => readonly T[]): readonly { node: T; slice: SliceSyntax; scope: readonly string[] }[] {
        const byName = this.index(select);
        const candidates = (reference: string) => {
            const parts = reference.split('.');
            const named = byName.get(parts.at(-1)!) ?? [];
            const qualifiers = parts.slice(0, -1);
            if (qualifiers.length > 0) return named.filter(entry => qualifiers.length <= entry.scope.length && qualifiers.every((part, index) => entry.scope[entry.scope.length - qualifiers.length + index] === part));
            for (let depth = scope.length; depth >= 0; depth--) {
                const visible = named.filter(entry => depth <= entry.scope.length && scope.slice(0, depth).every((part, index) => entry.scope[index] === part));
                if (visible.length > 0) return visible;
            }
            return [];
        };
        let matches = candidates(name);
        if (matches.length === 0) {
            const imports = this.application.imports.filter(imported => imported.qualifiedName.split('.').at(-1) === name);
            if (imports.length === 1) matches = candidates(imports[0].qualifiedName);
        }
        return matches;
    }

    eventInScope(name: string, scope: readonly string[]) {
        return this.resolveInScope(name, scope, this.eventsOf)?.node ?? null;
    }

    event(name: string, from: SliceSyntax) {
        let resolved = this.resolvedEvents.get(from);
        if (resolved === undefined) this.resolvedEvents.set(from, resolved = new Map());
        if (!resolved.has(name)) resolved.set(name, this.resolve(name, from, this.eventsOf)?.node ?? null);
        return resolved.get(name)!;
    }

    // Declarations by name, built once per selector. Selectors passed as stable functions (such as the event selector) reuse
    // their index across calls; inline selectors build one per call, which costs the same single pass as a linear scan.
    private index<T extends { readonly name: string }>(select: (slice: SliceSyntax) => readonly T[]): Map<string, { node: T; slice: SliceSyntax; scope: readonly string[] }[]> {
        const cached = this.indexes.get(select);
        if (cached !== undefined) return cached as Map<string, { node: T; slice: SliceSyntax; scope: readonly string[] }[]>;
        const byName = new Map<string, { node: T; slice: SliceSyntax; scope: readonly string[] }[]>();
        for (const entry of this.slices) {
            for (const node of select(entry.slice)) {
                const named = byName.get(node.name);
                const indexed = { node, slice: entry.slice, scope: entry.scope };
                if (named === undefined) byName.set(node.name, [indexed]); else named.push(indexed);
            }
        }
        this.indexes.set(select, byName);
        return byName;
    }

    property(properties: readonly PropertySyntax[] | null, path: string): PropertySyntax | null {
        const parts = path.split('.');
        for (const [index, part] of parts.entries()) {
            const matches: readonly PropertySyntax[] = properties?.filter(property => property.name === part) ?? [];
            if (matches.length !== 1) return null;
            const property = matches[0];
            if (index === parts.length - 1) return property;
            if (this.isScalar(property.type.name)) return null;
            properties = this.types.get(property.type.name)?.properties ?? null;
        }
        return null;
    }

    isScalar(name: string): boolean {
        return this.scalarTypes.has(name);
    }

    compatible(source: TypeRefSyntax, target: TypeRefSyntax): boolean | null {
        return this.knownTypes.has(source.name) && this.knownTypes.has(target.name)
            ? source.name === target.name && source.isCollection === target.isCollection && (!source.isOptional || target.isOptional) : null;
    }
}
