// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CancellationToken, editor } from 'monaco-editor';
import { describe, expect, it, vi } from 'vitest';
import type { Monaco } from '../language';
import { createDocumentSymbolProvider } from '../monaco-document-symbols';

const monaco = {
    Range: class {
        constructor(readonly startLineNumber: number, readonly startColumn: number, readonly endLineNumber: number, readonly endColumn: number) {}
    },
    languages: { SymbolKind: { Namespace: 2, Event: 23 } },
} as unknown as Monaco;

const token = { isCancellationRequested: false } as CancellationToken;

describe('when navigating a Monaco document', () => {
    it('should reuse symbols until the text changes and select the identifier after an edit', async () => {
        const provider = createDocumentSymbolProvider(monaco);
        let version = 1;
        const lines = vi.fn(() => ['module Orders', version === 1 ? '  event Placed' : '  public event OrderPlaced', '  description "Orders"']);
        const model = { getVersionId: () => version, getLinesContent: lines } as unknown as editor.ITextModel;

        const beforeEdit = await provider.provideDocumentSymbols(model, token);
        await provider.provideDocumentSymbols(model, token);
        expect(lines).toHaveBeenCalledTimes(1);
        version++;
        const afterEdit = await provider.provideDocumentSymbols(model, token);

        expect(beforeEdit?.[0].children?.map(child => child.name)).toEqual(['Placed']);
        expect(afterEdit?.[0].children?.[0]).toMatchObject({
            name: 'OrderPlaced', kind: 23,
            range: { startLineNumber: 2, startColumn: 3, endLineNumber: 2, endColumn: 27 },
            selectionRange: { startLineNumber: 2, startColumn: 16, endLineNumber: 2, endColumn: 27 },
        });
    });
});
