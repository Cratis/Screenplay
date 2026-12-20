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
            get textDocuments() { return host.documents; },
            getWorkspaceFolder: () => folder,
            findFiles: async () => ['/repo/model.play', '/repo/other.play', '/repo/third.play'].map(file => stub.Uri.file(file)),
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

// A buffer closed during a reload, reopened with unsaved edits while another file is read again and closed once
// more before the reload publishes, has discarded its edits: the snapshot holds what is on disk.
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
        const other = open('other');
        host.documents = [model, other];
        const gate = () => {
            let release!: () => void;
            const wait = new Promise<void>(resolve => { release = resolve; });
            return { release: () => release(), wait };
        };
        const thirdRead = gate();
        const modelRead = gate();
        host.readFile = async uri => {
            if (uri.fsPath === '/repo/third.play') await thirdRead.wait;
            if (uri.fsPath === '/repo/model.play') await modelRead.wait;
            if (uri.fsPath === '/repo/other.play') host.documents.forEach(close);
            return new TextEncoder().encode(uri.fsPath === '/repo/other.play' ? 'concept Saved' : '');
        };
        const index = new ApplicationIndex();
        const tick = () => new Promise(resolve => setTimeout(resolve, 0));

        const reload = index.load();
        await tick();
        close(model);
        close(other);
        thirdRead.release();
        await tick();
        // Reopened while model.play is read again, and closed again as soon as the file is read, whichever way it is read.
        const reopened: Document = { ...other, getText: () => { close(reopened); return 'concept Discarded'; } };
        host.documents = [reopened];
        modelRead.release();
        await reload;

        published = (await index.applicationAt(vscode.Uri.file('/repo')))?.sources.find(source => source.path === 'other.play')?.source;
        index.dispose();
    });

    it('should publish the saved text of the file', () => String(published).should.equal('concept Saved'));
});
