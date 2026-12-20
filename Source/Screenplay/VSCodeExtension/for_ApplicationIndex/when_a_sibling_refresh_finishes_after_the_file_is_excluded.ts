// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as fs from 'node:fs';
import * as os from 'node:os';
import * as path from 'node:path';
import { afterAll, beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { matchesFilesExclude } from '../FilesExclude';

const exclude = { '**/*.play': { when: '$(basename).locked' } };

const host = vi.hoisted(() => ({
    root: '',
    readFile: undefined as unknown as (uri: { fsPath: string }) => Promise<Uint8Array>,
    siblingDeleted: undefined as unknown as { fire(uri: unknown): void; event: (listener: (uri: unknown) => void) => { dispose(): void } },
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = () => ({ uri: stub.Uri.file(host.root) });
    const subscribe = () => ({ dispose() {} });
    host.siblingDeleted = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            get workspaceFolders() { return [folder()]; },
            textDocuments: [],
            getWorkspaceFolder: folder,
            findFiles: async () => fs.readdirSync(host.root)
                .filter(name => name.endsWith('.play') && !matchesFilesExclude(name, exclude, sibling => fs.existsSync(path.join(host.root, sibling))))
                .map(name => stub.Uri.file(path.join(host.root, name))),
            fs: { readFile: (uri: { fsPath: string }) => host.readFile(uri) },
            createFileSystemWatcher: (pattern: string) => pattern === '**/*'
                ? { onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: host.siblingDeleted.event, dispose() {} }
                : { onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} },
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => exclude }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// A file whose sibling was removed is read again, but when it is excluded once more before the read finishes
// the result is dropped: a pending refresh never inserts a file that became excluded meanwhile.
describe('when a sibling refresh finishes after the file is excluded', () => {
    let paths: string[];

    beforeAll(async () => {
        host.root = fs.mkdtempSync(path.join(os.tmpdir(), 'screenplay-sibling-pending-'));
        fs.writeFileSync(path.join(host.root, 'model.play'), '');
        fs.writeFileSync(path.join(host.root, 'secret.play'), '');
        const lock = path.join(host.root, 'secret.locked');
        fs.writeFileSync(lock, '');
        let release!: () => void;
        const wait = new Promise<void>(resolve => { release = resolve; });
        let held = false;
        let readStarted!: () => void;
        const started = new Promise<void>(resolve => { readStarted = resolve; });
        host.readFile = async uri => {
            if (held && uri.fsPath.endsWith('secret.play')) {
                readStarted();
                await wait;
            }
            return new TextEncoder().encode('concept Disk');
        };
        const index = new ApplicationIndex();
        await index.load();
        const tick = () => new Promise(resolve => setTimeout(resolve, 0));

        held = true;
        fs.rmSync(lock);
        host.siblingDeleted.fire(vscode.Uri.file(lock));
        await started;
        fs.writeFileSync(lock, '');
        release();
        await tick();
        paths = [...(await index.applicationAt(vscode.Uri.file(host.root)))?.paths ?? []].sort();
        index.dispose();
    });

    afterAll(() => fs.rmSync(host.root, { recursive: true, force: true }));

    it('should not insert the excluded file', () => paths.should.deep.equal(['model.play']));
});
