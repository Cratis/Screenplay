// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, expect, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

const workspaceFolder = '/repo';
const files = vi.hoisted(() => [
    '/repo/Screenplay/application.play',
    '/repo/Screenplay/Deliveries/deliveries.play',
    '/repo/Other/loose.play',
    '/repo/.ai-work/copy/Screenplay/application.play',
    '/repo/.ai-work/copy/Screenplay/Deliveries/deliveries.play',
    '/repo/node_modules/package/sample.play',
]);
const searches = vi.hoisted(() => [] as { exclude: unknown }[]);

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    return {
        ...stub,
        EventEmitter: class { event = subscribe; fire() {} dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            findFiles: async (_include: unknown, exclude?: unknown) => {
                searches.push({ exclude });
                return files.map(file => stub.Uri.file(file));
            },
            fs: { readFile: async () => new TextEncoder().encode('') },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// A workspace whose model lives in a folder of its own, beside loose files and an agent's scratch copies of
// the same model. Compiling the copies with the model made the editor take minutes to validate one file.
describe('when loading a workspace', () => {
    const index = new ApplicationIndex();
    const fileOf = (file: string) => index.fileOf(vscode.Uri.file(file));

    beforeAll(() => index.load());

    it('should let the user\'s files.exclude apply to the search', () => {
        expect(searches.map(search => search.exclude)).toEqual([undefined]);
    });

    it('should root a file in the nearest folder holding an application.play', () => {
        const file = fileOf('/repo/Screenplay/Deliveries/deliveries.play');
        expect(file?.root.fsPath).toBe('/repo/Screenplay');
        expect(file?.path).toBe('Deliveries/deliveries.play');
    });

    it('should hold only the files of that application in it', () => {
        expect([...fileOf('/repo/Screenplay/application.play')!.application.paths].sort()).toEqual(['Deliveries/deliveries.play', 'application.play']);
    });

    it('should root a file outside every application in the workspace folder', () => {
        const file = fileOf('/repo/Other/loose.play');
        expect(file?.root.fsPath).toBe(workspaceFolder);
        expect(file?.application.paths).toEqual(['Other/loose.play']);
    });
});
