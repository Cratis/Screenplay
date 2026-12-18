// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { editor, languages } from 'monaco-editor';
import { describe, expect, it, vi } from 'vitest';
import { languageId, register } from '../index';
import type { Monaco } from '../language';

function registeredProvider(setModelMarkers: (model: editor.ITextModel, owner: string, markers: editor.IMarkerData[]) => void): languages.DocumentFormattingEditProvider {
    let formatting: languages.DocumentFormattingEditProvider | undefined;
    const monaco = {
        MarkerSeverity: { Info: 2 },
        languages: {
            register() {}, setLanguageConfiguration() {}, setMonarchTokensProvider() {},
            registerCompletionItemProvider() {}, registerInlineCompletionsProvider() {}, registerHoverProvider() {},
            registerDefinitionProvider() {}, registerDocumentSymbolProvider() {}, registerDocumentSemanticTokensProvider() {}, registerInlayHintsProvider() {}, registerCodeActionProvider() {},
            registerDocumentFormattingEditProvider: (language: string, provider: languages.DocumentFormattingEditProvider) => {
                if (language === languageId) formatting = provider;
            },
        },
        editor: { getModels: () => [], onDidCreateModel() {}, defineTheme() {}, setModelMarkers },
    } as unknown as Monaco;
    register(monaco);
    return formatting!;
}

const range = { startLineNumber: 1, startColumn: 1, endLineNumber: 3, endColumn: 1 };
const formatted = 'type Record\r\n  name String\r\n';

describe('when formatting a Monaco document', () => {
    it.each([
        { source: 'type Record\r\n   name   String\r\n', edits: [{ range, text: formatted }], refused: false },
        { source: formatted, edits: [], refused: false },
        { source: 'type Record\r\n   ???\r\n', edits: [], refused: true },
    ])('should edit only when safe and necessary and report refusals ($source)', async ({ source, edits, refused }) => {
        let change: (() => void) | undefined;
        const model = {
            getValue: () => source, getFullModelRange: () => range, uri: { path: '/record.play' },
            onDidChangeContent: (callback: () => void) => { change = callback; return { dispose() {} }; },
        } as unknown as editor.ITextModel;
        const markers = vi.fn<(model: editor.ITextModel, owner: string, markers: editor.IMarkerData[]) => void>();
        const provider = registeredProvider(markers);
        expect(await provider.provideDocumentFormattingEdits(model, {} as never, {} as never)).toEqual(edits);
        expect(markers).toHaveBeenCalledTimes(refused ? 1 : 0);
        if (refused) {
            expect(markers.mock.lastCall?.[2][0].message).toMatch(/PLAY\d+/);
            change?.();
            expect(markers.mock.lastCall?.[2]).toEqual([]);
        }
    });
});
