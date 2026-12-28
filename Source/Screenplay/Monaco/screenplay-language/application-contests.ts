// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '@cratis/screenplay-compiler';

// Which documents of an application can change the merged result when they move to the end of the
// document order. This mirrors the first-wins rules of mergeDocuments, mergeModules, mergeFeatures
// and combineAuthorization in the compiler's PlayFolderMerge. It is deliberately conservative:
// every name is compared in lower case, and a path is marked whenever it shares a first-wins
// decision with another document.
export interface ContestDocument {
    readonly path: string;
    // An ApplicationSyntax; left opaque so the package declarations do not name the compiler.
    readonly value: unknown;
}

type Part = { readonly path: string; readonly node: ModuleSyntax | FeatureSyntax };
type Named = { readonly name: string };

const lowerNames = (items: readonly Named[] | undefined): string[] => (items ?? []).map(item => item.name.toLowerCase());

class Contests {
    readonly contested = new Set<string>();

    // A name that two or more documents declare is decided by the document order.
    shareNames(entries: readonly (readonly [string, readonly string[]])[]): void {
        const owners = new Map<string, Set<string>>();
        for (const [path, names] of entries) for (const name of names) {
            const paths = owners.get(name) ?? new Set<string>();
            owners.set(name, paths.add(path));
        }
        for (const paths of owners.values()) if (paths.size > 1) paths.forEach(path => this.contested.add(path));
    }

    // A singular declaration kept from the first document that has one.
    singular(documents: readonly { path: string; value: ApplicationSyntax }[], present: (value: ApplicationSyntax) => boolean): void {
        const holders = documents.filter(document => present(document.value));
        if (holders.length > 1) holders.forEach(document => this.contested.add(document.path));
    }

    groups(parts: readonly Part[]): void {
        const groups = new Map<string, Part[]>();
        for (const part of parts) {
            const key = part.node.name.toLowerCase();
            groups.set(key, [...(groups.get(key) ?? []), part]);
        }
        for (const group of groups.values()) if (group.length > 1) this.group(group);
    }

    private group(parts: readonly Part[]): void {
        const written = parts.filter(part => !part.node.isPlacement);
        const candidates = written.length > 0 ? written : parts;
        if (candidates.length > 1) this.contested.add(candidates[0].path);
        for (const carries of [
            (part: Part) => part.node.description !== null,
            (part: Part) => part.node.documentation != null,
            (part: Part) => part.node.authorize !== null,
        ]) {
            const carriers = parts.filter(carries);
            if (carriers.length > 1) carriers.forEach(part => this.contested.add(part.path));
        }
        const named = (names: (part: Part) => readonly string[]) => this.shareNames(parts.map(part => [part.path, names(part)] as const));
        named(part => lowerNames(part.node.purposes));
        if (parts.some(part => part.node.kind === 'ModuleSyntax')) {
            named(part => lowerNames((part.node as ModuleSyntax).screenTemplates));
            named(part => lowerNames((part.node as ModuleSyntax).dialogTemplates));
        } else {
            named(part => lowerNames((part.node as FeatureSyntax).slices));
        }
        this.groups(parts.flatMap(part => part.node.features.map(node => ({ path: part.path, node }))));
    }
}

function slicesOf(features: readonly FeatureSyntax[]): FeatureSyntax['slices'][number][] {
    return features.flatMap(feature => [...feature.slices, ...slicesOf(feature.features)]);
}

export function contestedPaths(input: readonly ContestDocument[]): ReadonlySet<string> {
    const documents = input.map(document => ({ path: document.path, value: document.value as ApplicationSyntax }));
    const contests = new Contests();
    const shared = (names: (value: ApplicationSyntax) => readonly string[]) => contests.shareNames(documents.map(document => [document.path, names(document.value)] as const));
    // Concepts and types share one namespace.
    shared(value => [...lowerNames(value.concepts), ...lowerNames(value.types)]);
    for (const kind of ['personas', 'users', 'storylines', 'shapes', 'policies', 'stateMachines', 'workflows', 'purposes', 'audiences', 'availabilities', 'layouts', 'themes', 'rehearsals', 'roles', 'groups', 'systems', 'eventSources', 'sinks', 'services'] as const) {
        shared(value => lowerNames(value[kind] as readonly Named[] | undefined));
    }
    const slices = (value: ApplicationSyntax) => slicesOf(value.modules.flatMap(module => module.features));
    shared(value => slices(value).flatMap(slice => lowerNames(slice.events)));
    shared(value => slices(value).flatMap(slice => lowerNames(slice.operations)));
    shared(value => (value.imports ?? []).map(imported => imported.qualifiedName));

    contests.singular(documents, value => value.identity != null);
    contests.singular(documents, value => value.context != null);
    contests.singular(documents, value => value.agents != null);
    contests.singular(documents, value => (value.designSystems?.length ?? 0) > 0);
    contests.singular(documents, value => value.commandReadMode != null);
    contests.singular(documents, value => value.timeZone != null);
    contests.singular(documents, value => value.defaultLocale != null);
    contests.singular(documents, value => value.reactionProductionMode != null);
    contests.singular(documents, value => value.domain != null);

    // The numeric mode comes from the first asserting document; mixed modes are reported against the others.
    const modes = new Set(documents.map(document => JSON.stringify(document.value.sourceOptions ?? null)));
    if (modes.size > 1) documents.forEach(document => contests.contested.add(document.path));

    contests.groups(documents.flatMap(document => document.value.modules.map(node => ({ path: document.path, node }))));
    return contests.contested;
}
