// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { Emitter } from '../vscode.stub';

const host = vi.hoisted(() => ({
    document: undefined as unknown as { uri: unknown; languageId: string; text: string; getText(): string },
    readFile: undefined as unknown as (uri: { fsPath: string }) => Promise<Uint8Array>,
    changed: undefined as unknown as { fire(event: unknown): void; event: (listener: (event: unknown) => void) => { dispose(): void } },
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    host.changed = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            get textDocuments() { return [host.document]; },
            getWorkspaceFolder: () => folder,
            findFiles: async () => ['/repo/model.play', '/repo/other.play'].map(file => stub.Uri.file(file)),
            fs: { readFile: (uri: { fsPath: string }) => host.readFile(uri) },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: host.changed.event,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// An edit accepted while the reload is still reading must survive the reload being published.
describe('when a buffer changes during a reload', () => {
    let published: string | undefined;

    beforeAll(async () => {
        const model = vscode.Uri.file('/repo/model.play');
        const document = { uri: model, languageId: 'screenplay', text: 'concept Old', getText() { return this.text; } };
        host.document = document;
        let finishRead!: () => void;
        const held = new Promise<void>(resolve => { finishRead = resolve; });
        host.readFile = async () => { await held; return new TextEncoder().encode(''); };
        const index = new ApplicationIndex();

        const reload = index.load();
        await new Promise(resolve => setTimeout(resolve, 0));
        document.text = 'concept New';
        host.changed.fire({ document });
        finishRead();
        await reload;

        published = (await index.applicationAt(vscode.Uri.file('/repo')))?.sources.find(source => source.path === 'model.play')?.source;
        index.dispose();
    });

    it('should publish the text of the buffer as it last was', () => String(published).should.equal('concept New'));
});
