// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

const host = vi.hoisted(() => ({
    exclude: { '**/generated': true } as Record<string, unknown>,
    opened: undefined as unknown as { fire(document: unknown): void; event: (listener: (document: unknown) => void) => { dispose(): void } },
    created: undefined as unknown as { fire(uri: unknown): void; event: (listener: (uri: unknown) => void) => { dispose(): void } },
    configurationChanged: undefined as unknown as { fire(event: unknown): void; event: (listener: (event: unknown) => void) => { dispose(): void } },
    searches: 0,
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    host.opened = new stub.Emitter();
    host.created = new stub.Emitter();
    host.configurationChanged = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            getConfiguration: () => ({ get: () => host.exclude }),
            findFiles: async () => {
                host.searches++;
                return [stub.Uri.file('/repo/model.play')];
            },
            fs: { readFile: async () => new TextEncoder().encode('concept Disk') },
            createFileSystemWatcher: () => ({ onDidCreate: host.created.event, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: host.opened.event,
            onDidCloseTextDocument: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
            onDidChangeConfiguration: host.configurationChanged.event,
        },
    };
});

// files.exclude is the user's word on what is not part of the model; opening or refreshing a file under it
// after startup must not bring it back.
describe('when a file is excluded by the workspace', () => {
    let paths: string[];
    let searchesBeforeChange: number;
    let searchesAfterChange: number;

    beforeAll(async () => {
        const index = new ApplicationIndex();
        await index.load();
        const excluded = vscode.Uri.file('/repo/generated/copy.play');
        host.opened.fire({ uri: excluded, languageId: 'screenplay', getText: () => 'concept Copy' });
        host.created.fire(excluded);
        await new Promise(resolve => setTimeout(resolve, 0));
        paths = (await index.applicationAt(vscode.Uri.file('/repo')))?.paths ?? [];

        searchesBeforeChange = host.searches;
        host.configurationChanged.fire({ affectsConfiguration: (section: string) => section === 'files.exclude' });
        await index.applicationAt(vscode.Uri.file('/repo'));
        searchesAfterChange = host.searches;
        index.dispose();
    });

    it('should keep the file out of the index when it is opened or refreshed from disk', () => paths.should.deep.equal(['model.play']));
    it('should load the workspace again when the exclusions change', () => (searchesAfterChange - searchesBeforeChange).should.equal(1));
});
