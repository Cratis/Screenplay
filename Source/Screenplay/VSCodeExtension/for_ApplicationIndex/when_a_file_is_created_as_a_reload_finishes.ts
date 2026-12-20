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
const pathsOf = async (index: ApplicationIndex, root: string) =>
    (await index.applicationAt(vscode.Uri.file(root)))?.paths.sort();

// A file created while a reload reads, however late, is in the index once the events have been applied: the
// reload publishes only after a final look at what arrived. One file is created at each successive step the
// reload takes after its last read finishes, so one of them lands wherever the reload is looking.
describe('when a file is created as a reload finishes', () => {
    const steps = Array.from({ length: 80 }, (_, step) => step);
    let missing: number[];

    beforeAll(async () => {
        missing = [];
        for (const step of steps) {
            host.disk = new Map([['/repo/model.play', 'concept Model'], ['/repo/slow.play', 'concept Slow']]);
            const slow = gate();
            host.readFile = async uri => {
                if (uri.fsPath === '/repo/slow.play') await slow.wait;
                return readDisk(uri);
            };
            const index = new ApplicationIndex();
            const reload = index.load();
            await tick();
            slow.release();
            for (let waited = 0; waited < step; waited++) await Promise.resolve();
            host.disk.set('/repo/created.play', 'concept Created');
            host.created.fire(vscode.Uri.file('/repo/created.play'));
            await reload;
            await tick();
            if (!(await pathsOf(index, '/repo'))?.includes('created.play')) missing.push(step);
            index.dispose();
        }
    });

    it('should index the file whenever it was created', () => missing.should.deep.equal([]));
});
