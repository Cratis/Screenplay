// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { CommandStreamCandidates } from '../CommandStreamCandidates';
import { splitLines } from '../SourceLineSplitter';

const documents = [
    'eventsource Account\n  stream Main\n  stream Audit',
    'import Account.Main\ntype Main\n  id String',
    'import Shapes.Key\nconcept Key : String',
];
const placed = (sources: readonly string[]) => sources.map(source => ({ lines: splitLines(source), placement: [] }));
const capture = (sources: readonly string[]) => CommandStreamCandidates.fromCaptured(placed(sources).map(({ lines, placement }) => CommandStreamCandidates.captureDocument(lines, placement)));
const answers = (candidates: CommandStreamCandidates) => ({
    sources: ['Account', 'Other'].map(name => candidates.hasSource(name)),
    types: ['Account.Main', 'Shapes.Key', 'Account.Audit'].map(name => candidates.hasPropertyType(name)),
    streams: ['Main', 'Audit', 'Other'].map(name => candidates.hasUniqueStream('Account', name)),
});

describe('when capturing documents one by one', () => {
    it('should resolve the same candidates as capturing placed documents at once', () => {
        const combined = answers(capture(documents));
        expect(combined).toEqual(answers(CommandStreamCandidates.capturePlaced(placed(documents))));
        expect(combined).toEqual({ sources: [true, false], types: [true, true, false], streams: [true, true, false] });
    });

    it('should fingerprint the same candidates regardless of document and stream order', () => {
        expect(capture([documents[2], 'eventsource Account\n  stream Audit\n  stream Main', documents[1]]).fingerprint).toBe(capture(documents).fingerprint);
    });

    it.each([
        ['source', 0, 'Account', 'Other'],
        ['stream', 0, 'Audit', 'Changed'],
        ['duplicate stream', 0, 'Audit', 'Main'],
        ['duplicate source', 0, '  stream Audit', 'eventsource Account\n  stream Audit'],
        ['type', 1, 'type Main', 'type Other'],
        ['concept', 2, 'concept Key', 'concept Other'],
        ['import', 2, 'Shapes.Key', 'Other.Key'],
    ] as const)('should change the fingerprint when a %s changes the candidates', (_kind, index, before, after) => {
        const changed = documents.map((source, document) => document === index ? source.replace(before, after) : source);
        expect(capture(changed).fingerprint).not.toBe(capture(documents).fingerprint);
    });
});
