// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

const host = vi.hoisted(() => ({
    document: undefined as unknown as { uri: unknown; languageId: string; getText(): string } | undefined,
    readFile: undefined as unknown as (uri: { fsPath: string }) => Promise<Uint8Array>,
    closed: undefined as unknown as { fire(document: unknown): void; event: (listener: (document: unknown) => void) => { dispose(): void } },
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    host.closed = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            get textDocuments() { return host.document === undefined ? [] : [host.document]; },
            getWorkspaceFolder: () => folder,
            findFiles: async () => ['/repo/model.play', '/repo/other.play'].map(file => stub.Uri.file(file)),
            fs: { readFile: (uri: { fsPath: string }) => host.readFile(uri) },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: host.closed.event,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// Changes discarded by closing a buffer while a reload reads must not appear in what the reload publishes.
describe('when a buffer is closed during a reload', () => {
    let published: string | undefined;

    beforeAll(async () => {
        const model = vscode.Uri.file('/repo/model.play');
        const document = { uri: model, languageId: 'screenplay', getText: () => 'concept Discarded' };
        host.document = document;
        let finishRead!: () => void;
        const held = new Promise<void>(resolve => { finishRead = resolve; });
        host.readFile = async uri => {
            if (uri.fsPath === '/repo/other.play') await held;
            return new TextEncoder().encode(uri.fsPath === '/repo/model.play' ? 'concept Saved' : '');
        };
        const index = new ApplicationIndex();

        const reload = index.load();
        await new Promise(resolve => setTimeout(resolve, 0));
        host.document = undefined;
        host.closed.fire(document);
        finishRead();
        await reload;

        published = (await index.applicationAt(vscode.Uri.file('/repo')))?.sources.find(source => source.path === 'model.play')?.source;
        index.dispose();
    });

    it('should publish the saved text of the file', () => String(published).should.equal('concept Saved'));
});
