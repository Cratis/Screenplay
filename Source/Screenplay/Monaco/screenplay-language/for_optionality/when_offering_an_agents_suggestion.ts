// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import type { CancellationToken, editor, languages, Range } from 'monaco-editor';
import { createCodeActionProvider } from '../code-actions';

const source = 'module M\n  feature F\n    slice StateView S\n      readmodel Row\n        id String\n      query ListRows => Row[]\n';
const range = { startLineNumber: 1, startColumn: 1, endLineNumber: 1, endColumn: 1 } as Range;
const token = { isCancellationRequested: false } as CancellationToken;

function model(path: string, text: string, version: number): editor.ITextModel {
    return {
        uri: { toString: () => `file:///${path}` },
        getValue: () => text,
        getVersionId: () => version,
        getPositionAt: (offset: number) => {
            const lines = text.slice(0, offset).split('\n');
            return { lineNumber: lines.length, column: lines.at(-1)!.length + 1 };
        },
    } as unknown as editor.ITextModel;
}

describe('when offering the Monaco agents suggestion', () => {
    it('should offer a marker-free quick fix on invocation and pin every analyzed buffer', async () => {
        const document = model('application.play', source, 1);
        const sibling = model('types.play', 'type Item\n  id String\n', 2);
        const models = new Map([['application.play', document], ['types.play', sibling]]);
        const result = await createCodeActionProvider(undefined, () => models).provideCodeActions(document, range, { markers: [], only: 'quickfix', trigger: 1 }, token);
        expect(result?.actions).toHaveLength(1);
        expect(result?.actions[0].kind).toBe('quickfix');
        expect(result?.actions[0].edit?.edits).toEqual([
            expect.objectContaining({ resource: document.uri, versionId: 1, textEdit: expect.objectContaining({ text: expect.stringContaining('query ListRows') }) }),
            expect.objectContaining({ resource: sibling.uri, versionId: 2, textEdit: expect.objectContaining({ text: '' }) }),
        ]);
    });

    it.each([
        { markers: [], only: 'quickfix', trigger: 2 },
        { markers: [], only: 'source.fixAll', trigger: 1 },
    ] satisfies languages.CodeActionContext[])('should not insert on automatic requests or fix-all (%j)', async context => {
        const result = await createCodeActionProvider().provideCodeActions(model('application.play', source, 1), range, context, token);
        expect(result?.actions).toEqual([]);
    });
});
