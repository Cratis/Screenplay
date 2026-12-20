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
    siblingCreated: undefined as unknown as { fire(uri: unknown): void; event: (listener: (uri: unknown) => void) => { dispose(): void } },
    siblingDeleted: undefined as unknown as { fire(uri: unknown): void; event: (listener: (uri: unknown) => void) => { dispose(): void } },
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = () => ({ uri: stub.Uri.file(host.root) });
    const subscribe = () => ({ dispose() {} });
    host.siblingCreated = new stub.Emitter();
    host.siblingDeleted = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            get workspaceFolders() { return [folder()]; },
            textDocuments: [],
            getWorkspaceFolder: folder,
            // The search applies the sibling conditions itself.
            findFiles: async () => fs.readdirSync(host.root)
                .filter(name => name.endsWith('.play') && !matchesFilesExclude(name, exclude, sibling => fs.existsSync(path.join(host.root, sibling))))
                .map(name => stub.Uri.file(path.join(host.root, name))),
            fs: { readFile: async () => new TextEncoder().encode('concept Disk') },
            createFileSystemWatcher: (pattern: string) => pattern === '**/*'
                ? { onDidCreate: host.siblingCreated.event, onDidChange: subscribe, onDidDelete: host.siblingDeleted.event, dispose() {} }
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

// A sibling that a files.exclude condition names decides whether a file is part of the model, so it creates
// or removes the file from the index when it appears or goes.
describe('when a sibling of a file is created or deleted', () => {
    let beforeLock: string[];
    let locked: string[];
    let unlocked: string[];

    beforeAll(async () => {
        host.root = fs.mkdtempSync(path.join(os.tmpdir(), 'screenplay-sibling-'));
        fs.writeFileSync(path.join(host.root, 'model.play'), '');
        fs.writeFileSync(path.join(host.root, 'secret.play'), '');
        const index = new ApplicationIndex();
        await index.load();
        const paths = async () => {
            await new Promise(resolve => setTimeout(resolve, 20));
            return [...(await index.applicationAt(vscode.Uri.file(host.root)))?.paths ?? []].sort();
        };
        beforeLock = await paths();

        const lock = path.join(host.root, 'secret.locked');
        fs.writeFileSync(lock, '');
        host.siblingCreated.fire(vscode.Uri.file(lock));
        locked = await paths();

        fs.rmSync(lock);
        host.siblingDeleted.fire(vscode.Uri.file(lock));
        unlocked = await paths();
        index.dispose();
    });

    afterAll(() => fs.rmSync(host.root, { recursive: true, force: true }));

    it('should index both files before the sibling exists', () => beforeLock.should.deep.equal(['model.play', 'secret.play']));
    it('should drop the file once the sibling is created', () => locked.should.deep.equal(['model.play']));
    it('should bring the file back once the sibling is deleted', () => unlocked.should.deep.equal(['model.play', 'secret.play']));
});
