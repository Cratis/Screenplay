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

// Reads what is on disk; a file that is not there is an error, as it is for the host.
const readDisk = async (uri: { fsPath: string }) => {
    const text = host.disk.get(uri.fsPath);
    if (text === undefined) throw Object.assign(new Error('ENOENT'), { code: 'ENOENT' });
    return new TextEncoder().encode(text);
};
const pathsOf = async (index: ApplicationIndex, root: string) =>
    (await index.applicationAt(vscode.Uri.file(root)))?.paths.sort();

// A folder whose application.play is gone by the time it is read is not an application, and its files stay in the
// application above.
describe('when a listed application file is deleted before it is read', () => {
    let outer: string[] | undefined;
    let nested: string[] | undefined;

    beforeAll(async () => {
        host.disk = new Map([['/repo/model.play', 'concept Model'], ['/repo/sub/application.play', 'concept Marker'], ['/repo/sub/inner.play', 'concept Inner']]);
        host.readFile = async uri => {
            if (uri.fsPath === '/repo/sub/application.play') host.disk.delete(uri.fsPath);
            return readDisk(uri);
        };
        const index = new ApplicationIndex();
        await index.load();
        outer = await pathsOf(index, '/repo');
        nested = await pathsOf(index, '/repo/sub');
        index.dispose();
    });

    it('should leave the files in the application above', () => String(outer).should.equal('model.play,sub/inner.play'));
    it('should not make the folder an application', () => String(nested).should.equal('undefined'));
});
