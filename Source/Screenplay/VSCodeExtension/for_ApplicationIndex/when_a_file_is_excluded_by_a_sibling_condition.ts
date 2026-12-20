// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as fs from 'node:fs';
import * as os from 'node:os';
import * as path from 'node:path';
import { afterAll, beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

const host = vi.hoisted(() => ({
    root: '',
    opened: undefined as unknown as { fire(document: unknown): void; event: (listener: (document: unknown) => void) => { dispose(): void } },
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const subscribe = () => ({ dispose() {} });
    host.opened = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            get workspaceFolders() { return [{ uri: stub.Uri.file(host.root) }]; },
            textDocuments: [],
            getWorkspaceFolder: () => ({ uri: stub.Uri.file(host.root) }),
            // The search applies the condition itself: it finds model.play only.
            findFiles: async () => [stub.Uri.file(`${host.root}/model.play`)],
            fs: { readFile: async () => new TextEncoder().encode('concept Disk') },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: host.opened.event,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => ({ '**/*.play': { when: '$(basename).locked' } }) }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

describe('when a file is excluded by a sibling condition', () => {
    let paths: string[];

    beforeAll(async () => {
        host.root = fs.mkdtempSync(path.join(os.tmpdir(), 'screenplay-exclude-'));
        fs.writeFileSync(path.join(host.root, 'model.play'), '');
        fs.writeFileSync(path.join(host.root, 'secret.play'), '');
        fs.writeFileSync(path.join(host.root, 'secret.locked'), '');
        const index = new ApplicationIndex();
        await index.load();
        host.opened.fire({ uri: vscode.Uri.file(`${host.root}/secret.play`), languageId: 'screenplay', getText: () => 'concept Secret' });
        await new Promise(resolve => setTimeout(resolve, 0));
        paths = (await index.applicationAt(vscode.Uri.file(host.root)))?.paths ?? [];
        index.dispose();
    });

    afterAll(() => fs.rmSync(host.root, { recursive: true, force: true }));

    it('should keep the file out of the index when it is opened', () => paths.should.not.include('secret.play'));
});
