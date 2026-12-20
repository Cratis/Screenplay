// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

type Emitter = { fire(value: unknown): void; event: (listener: (value: unknown) => void) => { dispose(): void } };
type Document = { uri: unknown; languageId: string; getText(): string };

const host = vi.hoisted(() => ({
    disk: new Map<string, string>(),
    documents: [] as Document[],
    readFile: undefined as unknown as (uri: { fsPath: string }) => Promise<Uint8Array>,
    created: undefined as unknown as Emitter,
    changed: undefined as unknown as Emitter,
    opened: undefined as unknown as Emitter,
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    host.created = new stub.Emitter();
    host.changed = new stub.Emitter();
    host.opened = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            get textDocuments() { return host.documents; },
            getWorkspaceFolder: () => folder,
            // What is on disk is what the search lists.
            findFiles: async () => Array.from(host.disk, ([file]) => file).sort().map(file => stub.Uri.file(file)),
            fs: { readFile: (uri: { fsPath: string }) => host.readFile(uri) },
            createFileSystemWatcher: (pattern: string) => pattern === '**/*.play'
                ? { onDidCreate: host.created.event, onDidChange: host.changed.event, onDidDelete: subscribe, dispose() {} }
                : { onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} },
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: host.opened.event,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

const tick = () => new Promise(resolve => setTimeout(resolve, 0));
const gate = () => {
    let release!: () => void;
    const wait = new Promise<void>(resolve => { release = resolve; });
    return { release: () => release(), wait };
};
// Reads what is on disk; a file that is not there is an error, as it is for the host.
const readDisk = async (uri: { fsPath: string }) => {
    const text = host.disk.get(uri.fsPath);
    if (text === undefined) throw Object.assign(new Error('ENOENT'), { code: 'ENOENT' });
    return new TextEncoder().encode(text);
};

// A read from disk that is still pending when the buffer opens, and finishes after a reload published the
// buffer, must not put the disk text over the unsaved one.
describe('when a pending read finishes after a buffer opened', () => {
    let text: string | undefined;

    beforeAll(async () => {
        host.disk = new Map([['/repo/model.play', 'concept Disk']]);
        let held = false;
        const started = gate();
        const pending = gate();
        host.readFile = async uri => {
            if (held) {
                held = false;
                started.release();
                await pending.wait;
            }
            return readDisk(uri);
        };
        const index = new ApplicationIndex();
        await index.load();

        held = true;
        host.changed.fire(vscode.Uri.file('/repo/model.play'));
        await started.wait;
        const document: Document = { uri: vscode.Uri.file('/repo/model.play'), languageId: 'screenplay', getText: () => 'concept Buffer' };
        host.documents = [document];
        host.opened.fire(document);
        await index.load();
        pending.release();
        await tick();
        text = (await index.applicationAt(vscode.Uri.file('/repo')))?.sources.find(source => source.path === 'model.play')?.source;
        index.dispose();
    });

    it('should keep the text of the buffer', () => String(text).should.equal('concept Buffer'));
});
