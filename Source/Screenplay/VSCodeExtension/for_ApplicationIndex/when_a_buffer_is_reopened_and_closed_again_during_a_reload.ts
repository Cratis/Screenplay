// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

type Document = { uri: unknown; languageId: string; getText(): string };

const host = vi.hoisted(() => ({
    documents: [] as Document[],
    readFile: undefined as unknown as (uri: { fsPath: string }) => Promise<Uint8Array>,
    closed: undefined as unknown as { fire(document: unknown): void; event: (listener: (document: unknown) => void) => { dispose(): void } },
    opened: undefined as unknown as { fire(document: unknown): void; event: (listener: (document: unknown) => void) => { dispose(): void } },
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    host.closed = new stub.Emitter();
    host.opened = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            get textDocuments() { return host.documents; },
            getWorkspaceFolder: () => folder,
            findFiles: async () => ['/repo/model.play', '/repo/other.play'].map(file => stub.Uri.file(file)),
            fs: { readFile: (uri: { fsPath: string }) => host.readFile(uri) },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: host.opened.event,
            onDidCloseTextDocument: host.closed.event,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// Keep the first close's disk read pending while the document reopens with unsaved edits and closes again.
// Neither the first read nor the discarded buffer may overwrite the second close's saved text.
describe('when a buffer is reopened and closed again during a reload', () => {
    let published: string | undefined;

    beforeAll(async () => {
        const open = (name: string): Document => ({ uri: vscode.Uri.file(`/repo/${name}.play`), languageId: 'screenplay', getText: () => 'concept Discarded' });
        const close = (document: Document) => {
            if (!host.documents.includes(document)) return;
            host.documents = host.documents.filter(candidate => candidate !== document);
            host.closed.fire(document);
        };
        const model = open('model');
        host.documents = [model];
        const gate = () => {
            let release!: () => void;
            const wait = new Promise<void>(resolve => { release = resolve; });
            return { release: () => release(), wait };
        };
        const scanStarted = gate();
        const scan = gate();
        const firstCloseStarted = gate();
        const firstClose = gate();
        let closes = 0;
        host.readFile = async uri => {
            if (uri.fsPath === '/repo/other.play') {
                scanStarted.release();
                await scan.wait;
                return new TextEncoder().encode('');
            }
            if (++closes === 1) {
                firstCloseStarted.release();
                await firstClose.wait;
                return new TextEncoder().encode('concept Superseded');
            }
            return new TextEncoder().encode('concept Saved');
        };
        const index = new ApplicationIndex();

        const reload = index.load();
        await scanStarted.wait;
        close(model);
        scan.release();
        await firstCloseStarted.wait;
        const reopened = open('model');
        host.documents = [reopened];
        host.opened.fire(reopened);
        close(reopened);
        firstClose.release();
        await reload;

        published = (await index.applicationAt(vscode.Uri.file('/repo')))?.sources.find(source => source.path === 'model.play')?.source;
        index.dispose();
    });

    it('should publish the saved text of the file', () => String(published).should.equal('concept Saved'));
});
