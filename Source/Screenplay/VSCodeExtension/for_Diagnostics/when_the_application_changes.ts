// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, expect, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { state, reset } from '../vscode.stub';
import { ApplicationIndex } from '../ApplicationIndex';
import { registerDiagnostics } from '../Diagnostics';

const editor = vi.hoisted(() => ({
    documents: [] as vscode.TextDocument[],
    written: [] as string[],
}));

vi.mock('vscode', async importOriginal => {
    const original = await importOriginal<typeof import('../vscode.stub')>();
    return {
        ...original,
        languages: {
            createDiagnosticCollection: () => ({
                set: (uri: vscode.Uri) => { editor.written.push(uri.fsPath); },
                delete: () => {},
                dispose: () => {},
            }),
        },
        workspace: {
            get textDocuments() { return editor.documents; },
            onDidOpenTextDocument: () => ({ dispose: () => {} }),
            onDidChangeTextDocument: () => ({ dispose: () => {} }),
            onDidCloseTextDocument: () => ({ dispose: () => {} }),
        },
    };
});

function document(path: string): vscode.TextDocument {
    return { languageId: 'screenplay', isClosed: false, uri: vscode.Uri.file(path), getText: () => '' } as unknown as vscode.TextDocument;
}

describe('when the application changes', () => {
    let changed: () => void;
    const shown = document('/shown.play');
    const hidden = document('/hidden.play');

    beforeEach(() => {
        reset();
        editor.documents = [shown, hidden];
        state.visibleTextEditors = [{ document: shown }];
        registerDiagnostics({ subscriptions: [] } as unknown as vscode.ExtensionContext, {
            fileOf: () => undefined,
            onDidChange: (listener: () => void) => { changed = listener; return { dispose: () => {} }; },
        } as unknown as ApplicationIndex);
        editor.written = [];
        changed();
    });

    it('should refresh only the document in a visible editor', () => expect(editor.written).toEqual(['/shown.play']));

    describe('and the hidden document is shown', () => {
        beforeEach(() => {
            editor.written = [];
            state.visibleTextEditors = [{ document: shown }, { document: hidden }];
            state.changedVisibleTextEditors.fire(state.visibleTextEditors as never);
        });

        it('should refresh the document that was skipped', () => expect(editor.written).toEqual(['/hidden.play']));

        it('should not refresh it again while the application is unchanged', () => {
            editor.written = [];
            state.changedVisibleTextEditors.fire(state.visibleTextEditors as never);
            expect(editor.written).toEqual([]);
        });
    });
});
