// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CapturedStreamCandidates } from '../Parsing/CapturedStreamCandidates';
import { parseForAuthoring } from '../ScreenplayCompiler';
import { PlacedDocumentReuse } from './PlacedDocumentReuse';
import { PlacedPlayDocument } from './PlayDocumentSource';
import { documentPlacement, PlayPlacement, samePlacement } from './PlayPlacement';

interface DocumentKey {
    readonly source: string;
    readonly placement: PlayPlacement;
    readonly languages: ReadonlySet<string> | undefined;
    readonly fingerprint?: string;
}

interface CachedResult<T> {
    readonly key: DocumentKey;
    readonly result: T;
}

function sameLanguages(left: ReadonlySet<string> | undefined, right: ReadonlySet<string> | undefined): boolean {
    return left === undefined ? right === undefined : right !== undefined && left.size === right.size && [...left].every(language => right.has(language));
}

function sameKey(left: DocumentKey, right: DocumentKey): boolean {
    return left.source === right.source && left.fingerprint === right.fingerprint
        && samePlacement(left.placement, right.placement) && sameLanguages(left.languages, right.languages);
}

function reuseResult<T>(previous: CachedResult<T> | undefined, key: DocumentKey, compute: () => T): CachedResult<T> {
    if (previous && sameKey(previous.key, key)) return previous;
    const { placement, languages } = key;
    return { key: { ...key, placement: [...placement], languages: languages === undefined ? undefined : new Set(languages) }, result: compute() };
}

export class PlacedDocumentCache implements PlacedDocumentReuse {
    private readonly paths = new Map<string, {
        captured?: CachedResult<CapturedStreamCandidates>;
        parsed?: CachedResult<ReturnType<typeof parseForAuthoring>>;
    }>();

    constructor(private readonly maxPaths = 4096) {}

    captured(document: PlacedPlayDocument, languages: ReadonlySet<string> | undefined, capture: () => CapturedStreamCandidates): CapturedStreamCandidates {
        const entry = this.entryFor(document.path);
        entry.captured = reuseResult(entry.captured, { source: document.source, placement: document.placement, languages }, capture);
        return entry.captured.result;
    }

    parsed(document: PlacedPlayDocument, fingerprint: string, languages: ReadonlySet<string> | undefined, parse: () => ReturnType<typeof parseForAuthoring>): ReturnType<typeof parseForAuthoring> {
        const entry = this.entryFor(document.path);
        const placement = document.isPlacementResolved === false ? documentPlacement : document.placement;
        entry.parsed = reuseResult(entry.parsed, { source: document.source, placement, languages, fingerprint }, parse);
        return entry.parsed.result;
    }

    forget(path: string): void {
        this.paths.delete(path);
    }

    private entryFor(path: string) {
        const entry = this.paths.get(path) ?? {};
        // Map iteration order tracks recency across both per-path results.
        this.paths.delete(path);
        this.paths.set(path, entry);
        if (this.paths.size > this.maxPaths) this.paths.delete(this.paths.keys().next().value!);
        return entry;
    }
}
