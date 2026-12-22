// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { AuthoringDocument } from './AuthoringDocument';
import { contestedPaths } from './application-contests';

// One application revision is analysed once and each file's analysis is projected from it. The
// per-file analysis puts the current buffer last in the document order, so it is only identical
// for a file whose position cannot change a merge outcome (see contestedPaths) and whose buffer is
// the registered text. Every other file takes the per-file path unchanged.
export interface SharedAnalysisEngine<TShared, TAnalysis> {
    parse(documents: readonly AuthoringDocument[], capture: (path: string, value: unknown) => void): TShared;
    project(shared: TShared, path: string): TAnalysis;
}

interface Snapshot {
    readonly path: string;
    readonly source: string;
    readonly placement: readonly string[];
    readonly resolved: boolean;
}

interface Registration {
    readonly documents: readonly AuthoringDocument[];
    readonly snapshots: readonly Snapshot[];
}

interface Entry {
    built?: { readonly shared: unknown; readonly contested: ReadonlySet<string> };
    readonly projections: Map<string, unknown>;
}

const entryLimit = 4;
const registrations = new WeakMap<AuthoringDocument, Registration>();
// Most recently used last. Holds at most entryLimit parsed applications strongly.
const entries = new Map<Registration, Entry>();

const snapshotOf = (document: AuthoringDocument): Snapshot => ({
    path: document.path,
    source: document.source,
    placement: document.placement?.slice() ?? [],
    resolved: document.isPlacementResolved !== false,
});

function matches(snapshot: Snapshot, document: AuthoringDocument): boolean {
    const placement = document.placement ?? [];
    return snapshot.path === document.path && snapshot.source === document.source &&
        snapshot.resolved === (document.isPlacementResolved !== false) &&
        snapshot.placement.length === placement.length && snapshot.placement.every((part, index) => part === placement[index]);
}

// Registers the documents of one compilation. Callers hand the same document objects back through
// the other-documents argument of responseAnalysis.
export function shareAuthoringApplication(documents: readonly AuthoringDocument[]): void {
    if (new Set(documents.map(document => document.path)).size !== documents.length) return;
    const registration: Registration = { documents, snapshots: documents.map(snapshotOf) };
    for (const document of documents) registrations.set(document, registration);
}

function entryOf(registration: Registration): Entry {
    let entry = entries.get(registration);
    if (entry === undefined) {
        entry = { projections: new Map() };
        if (entries.size >= entryLimit) entries.delete(entries.keys().next().value!);
    } else {
        entries.delete(registration);
    }
    entries.set(registration, entry);
    return entry;
}

function registeredFor(lines: readonly string[], otherSources: readonly (string | AuthoringDocument)[], placement: readonly string[] | undefined, path: string, isPlacementResolved: boolean): { registration: Registration; current: number } | undefined {
    const first = otherSources[0];
    if (typeof first !== 'object') return undefined;
    const registration = registrations.get(first);
    if (registration === undefined || registration.documents.length !== otherSources.length + 1) return undefined;
    const current = registration.documents.findIndex(document => document.path === path);
    if (current < 0) return undefined;
    let other = 0;
    for (const [index, document] of registration.documents.entries()) {
        if (!matches(registration.snapshots[index], document)) return undefined;
        if (index !== current && otherSources[other++] !== document) return undefined;
    }
    const snapshot = registration.snapshots[current];
    const buffer = { path, source: lines.join('\n'), placement, isPlacementResolved };
    return matches(snapshot, buffer) ? { registration, current } : undefined;
}

export function sharedAnalysis<TShared, TAnalysis>(engine: SharedAnalysisEngine<TShared, TAnalysis>, lines: readonly string[], otherSources: readonly (string | AuthoringDocument)[], placement: readonly string[] | undefined, path: string, isPlacementResolved: boolean): TAnalysis | undefined {
    const registered = registeredFor(lines, otherSources, placement, path, isPlacementResolved);
    if (registered === undefined) return undefined;
    const { registration } = registered;
    const entry = entryOf(registration);
    if (entry.built === undefined) {
        const values = new Map<string, unknown>();
        const shared = engine.parse(registration.documents, (documentPath, value) => values.set(documentPath, value));
        const complete = registration.documents.every(document => values.has(document.path));
        const contested = complete ? contestedPaths(registration.documents.map(document => ({ path: document.path, value: values.get(document.path)! })))
            : new Set(registration.documents.map(document => document.path));
        entry.built = { shared, contested };
    }
    if (entry.built.contested.has(path)) return undefined;
    if (!entry.projections.has(path)) entry.projections.set(path, engine.project(entry.built.shared as TShared, path));
    return entry.projections.get(path) as TAnalysis;
}

// The paths of a registered application that take the per-file analysis; undefined until one of
// its files has been analysed. For specs and diagnostics of the sharing itself.
export function contestedAnalysisPaths(documents: readonly AuthoringDocument[]): ReadonlySet<string> | undefined {
    const registration = documents.length > 0 ? registrations.get(documents[0]) : undefined;
    return registration === undefined ? undefined : entries.get(registration)?.built?.contested;
}
