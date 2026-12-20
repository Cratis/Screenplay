// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

type Emitter = { fire(uri: unknown): void; event: (listener: (uri: unknown) => void) => { dispose(): void } };

const host = vi.hoisted(() => ({
    disk: new Map<string, string>(),
    readFile: undefined as unknown as (uri: { fsPath: string }) => Promise<Uint8Array>,
    changed: undefined as unknown as Emitter,
    deleted: undefined as unknown as Emitter,
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    host.changed = new stub.Emitter();
    host.deleted = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            findFiles: async () => ['/repo/model.play', '/repo/gone.play', '/repo/slow.play'].map(file => stub.Uri.file(file)),
            fs: { readFile: (uri: { fsPath: string }) => host.readFile(uri) },
            createFileSystemWatcher: (pattern: string) => pattern === '**/*.play'
                ? { onDidCreate: subscribe, onDidChange: host.changed.event, onDidDelete: host.deleted.event, dispose() {} }
                : { onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} },
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// Reloads the workspace with the slow file held back, lets `during` happen to the files meanwhile and returns what is published.
async function reloadDuring(during: () => void): Promise<Map<string, string>> {
    host.disk = new Map([['/repo/model.play', 'concept Old'], ['/repo/gone.play', 'concept Gone'], ['/repo/slow.play', 'concept Slow']]);
    let release!: () => void;
    const wait = new Promise<void>(resolve => { release = resolve; });
    host.readFile = async uri => {
        const text = host.disk.get(uri.fsPath);
        if (uri.fsPath === '/repo/slow.play') await wait;
        if (text === undefined) throw Object.assign(new Error('ENOENT'), { code: 'ENOENT' });
        return new TextEncoder().encode(text);
    };
    const index = new ApplicationIndex();
    const tick = () => new Promise(resolve => setTimeout(resolve, 0));
    const reload = index.load();
    await tick();
    during();
    await tick();
    release();
    await reload;
    const sources = (await index.applicationAt(vscode.Uri.file('/repo')))?.sources ?? [];
    index.dispose();
    return new Map(sources.map(source => [source.path, source.source]));
}

// A change to a file that arrives while a reload reads is not lost when the reload publishes.
describe('when a file changes during a reload', () => {
    let published: Map<string, string>;

    beforeAll(async () => {
        published = await reloadDuring(() => {
            host.disk.set('/repo/model.play', 'concept New');
            host.changed.fire(vscode.Uri.file('/repo/model.play'));
        });
    });

    it('should publish the changed text', () => String(published.get('model.play')).should.equal('concept New'));
    it('should publish the files that did not change as read', () => String(published.get('slow.play')).should.equal('concept Slow'));
});
