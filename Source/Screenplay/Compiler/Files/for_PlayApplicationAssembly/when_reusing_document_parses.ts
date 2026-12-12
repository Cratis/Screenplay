// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { toSyntaxJson } from '../../Syntax/SyntaxJson';
import { PlacedDocumentCache } from '../PlacedDocumentCache';
import { parsePlacedDocuments } from '../PlayApplicationAssembly';
import { PlacedPlayDocument } from '../PlayDocumentSource';

const placement = ['Ordering', 'Orders'];
const documents: readonly PlacedPlayDocument[] = [
    { path: 'place.play', placement, source: 'slice StateChange PlaceOrder\n  command Place\n    id String\n    returns id\n  screen Entry\n    on submit\n      execute Place\n        on success\n          navigate to Entry\n            with id from id' },
    { path: 'cancel.play', placement, source: 'slice StateChange CancelOrder\n  command Cancel' },
    { path: 'duplicate.play', placement, source: 'slice StateChange PlaceOrder' },
    { path: 'sources.play', placement: [], source: 'eventsource Order\n  stream Main\n  stream Audit' },
    { path: 'unresolved.play', placement, isPlacementResolved: false, source: 'eventsource Unresolved\n  stream Main' },
];
const edited = documents.map(document => document.path === 'cancel.play' ? { ...document, source: `${document.source}\n    reason String` } : document);
const changedStream = documents.map(document => document.path === 'sources.play' ? { ...document, source: document.source.replace('Audit', 'History') } : document);
const parse = (sources: readonly PlacedPlayDocument[], cache?: PlacedDocumentCache) => parsePlacedDocuments(sources, undefined, true, cache);
const slices = (result: ReturnType<typeof parse>) => result.value.modules[0].features[0].slices;

function expectEquivalent(actual: ReturnType<typeof parse>, expected: ReturnType<typeof parse>) {
    expect(toSyntaxJson(actual.value)).toEqual(toSyntaxJson(expected.value));
    expect(actual.diagnostics).toEqual(expected.diagnostics);
    expect(actual.physicalEventSources).toEqual(expected.physicalEventSources);
    expect(actual.sourceInventoryComplete).toBe(expected.sourceInventoryComplete);
    expect(actual.continuationValues).toEqual(expected.continuationValues);
}

describe('when reusing document parses', () => {
    it('should keep assembly output and locations identical across an edit while retaining only unchanged slices', () => {
        const cache = new PlacedDocumentCache();
        const before = parse(documents, cache);
        const after = parse(edited, cache);
        expectEquivalent(before, parse(documents));
        expectEquivalent(after, parse(edited));
        expect(before.diagnostics.some(diagnostic => diagnostic.location.path === 'duplicate.play')).toBe(true);
        expect(before.physicalEventSources.map(source => source.placementResolved)).toEqual([true, false]);
        expect(before.continuationValues.some(value => value.text === 'id')).toBe(true);
        expect(slices(after)[0]).toBe(slices(before)[0]);
        expect(slices(after)[1]).not.toBe(slices(before)[1]);
    });

    it('should reparse every document when stream candidates change', () => {
        const cache = new PlacedDocumentCache();
        const parsedDocuments = (sources: readonly PlacedPlayDocument[]) => {
            const parsed = new Map<string, ReturnType<typeof parsePlacedDocuments>['value']>();
            const result = parsePlacedDocuments(sources, undefined, true, {
                captured: (...args) => cache.captured(...args),
                parsed: (...args) => {
                    const result = cache.parsed(...args);
                    parsed.set(args[0].path, result.value);
                    return result;
                },
            });
            return { result, parsed };
        };
        const before = parsedDocuments(documents);
        const after = parsedDocuments(changedStream);
        expectEquivalent(after.result, parse(changedStream));
        for (const { path } of documents) expect(after.parsed.get(path)).not.toBe(before.parsed.get(path));
    });

    it('should evict the least recently used path and stop sharing forgotten parses', () => {
        const cache = new PlacedDocumentCache(2);
        const first = parse(documents.slice(0, 1), cache);
        const second = parse(documents.slice(1, 2), cache);
        expect(slices(parse(documents.slice(0, 1), cache))[0]).toBe(slices(first)[0]);
        parse(documents.slice(2, 3), cache);
        expect(slices(parse(documents.slice(0, 1), cache))[0]).toBe(slices(first)[0]);
        expect(slices(parse(documents.slice(1, 2), cache))[0]).not.toBe(slices(second)[0]);
        cache.forget(documents[0].path);
        expect(slices(parse(documents.slice(0, 1), cache))[0]).not.toBe(slices(first)[0]);
    });
});
