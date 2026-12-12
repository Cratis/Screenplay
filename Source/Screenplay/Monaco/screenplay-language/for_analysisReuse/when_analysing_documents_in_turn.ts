// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it, vi } from 'vitest';
import type { AuthoringDocument } from '../AuthoringDocument';

const placement = ['Ordering', 'Orders'];
const fragment = { path: 'fragment.play', source: 'command Rename\n  projectId Uuid identifier\n  returns projectId\n  produces event Renamed' };
const place = { path: 'place.play', placement, source: 'slice StateChange PlaceOrder\n  command Place\n    id Uuid identifier\n    returns id\n    produces event Placed' };
const duplicate = { path: 'duplicate.play', placement, source: 'slice StateChange PlaceOrder\n  command Other\n    otherId Uuid identifier\n    returns otherId\n    produces event OtherPlaced' };

async function loadAnalysis() {
    const { mergeSymbols } = await import('../symbols');
    const { validateLines } = await import('../validation');
    const { responseTokens } = await import('../response-tokens');
    const { destinationHints } = await import('../production-destinations');
    return (current: AuthoringDocument, documents: readonly AuthoringDocument[]) => {
        const lines = current.source.split('\n');
        const application = { ...mergeSymbols(), authoringDocuments: documents, authoringPath: current.path, authoringPlacement: current.placement };
        return { diagnostics: validateLines(lines, { application }), tokens: responseTokens(lines, application), hints: destinationHints(lines, application) };
    };
}

describe('when analysing documents in turn', () => {
    it('should preserve cold diagnostics, tokens and hints, including fragment locations, across buffers and edits', async () => {
        const documents = [fragment, place, duplicate];
        const edited = [place, duplicate, fragment].map(document => document === place ? { ...place, source: place.source.replace('    returns id', '    returns id\n    comment String') } : document);
        const revisions = [documents, edited];
        vi.resetModules();
        const analyze = await loadAnalysis();
        const warm = revisions.map(files => files.map(document => analyze(document, files)));

        for (const [revision, files] of revisions.entries()) {
            for (const [index, document] of files.entries()) {
                vi.resetModules();
                const cold = await loadAnalysis();
                expect(warm[revision][index]).toEqual(cold(document, files));
            }
        }

        expect(warm[1][2]).toEqual(warm[0][0]);
        expect(warm[1][2].tokens).toContainEqual({ line: 2, column: 2, length: 7, type: 0 });
        expect(warm[1][2].hints).toEqual([{ line: 3, column: '  produces event Renamed'.length + 1, label: 'for projectId' }]);
    });
});
