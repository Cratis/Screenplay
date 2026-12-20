// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../../ApplicationIndex';
import type { Emitter } from '../../vscode.stub';

export { ApplicationIndex, vscode };

export const host = vi.hoisted(() => ({
    disk: new Map<string, string>(),
    exclude: {} as Record<string, boolean>,
    readFile: vi.fn<(uri: vscode.Uri) => Promise<Uint8Array>>(),
    findFiles: vi.fn<() => Promise<vscode.Uri[]>>(),
    created: undefined as unknown as Emitter,
    changed: undefined as unknown as Emitter,
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    host.created = new stub.Emitter();
    host.changed = new stub.Emitter();
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            findFiles: host.findFiles,
            fs: { readFile: host.readFile },
            createFileSystemWatcher: (pattern: string) => pattern === '**/*.play'
                ? { onDidCreate: host.created.event, onDidChange: host.changed.event, onDidDelete: subscribe, dispose() {} }
                : { onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} },
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => host.exclude }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

export function givenFiles(files: [string, string][]) {
    host.disk = new Map(files);
    host.findFiles.mockImplementation(async () => [...host.disk.keys()].map(vscode.Uri.file));
    host.readFile.mockImplementation(readDisk);
}

export function createFile(uri: vscode.Uri): void {
    host.created.fire(uri as never);
}

export function changeFile(uri: vscode.Uri): void {
    host.changed.fire(uri as never);
}

export async function readDisk(uri: vscode.Uri): Promise<Uint8Array> {
    const text = host.disk.get(uri.fsPath);
    if (text === undefined) throw Object.assign(new Error('ENOENT'), { code: 'ENOENT' });
    return new TextEncoder().encode(text);
}

export function gate() {
    let release!: () => void;
    const wait = new Promise<void>(resolve => { release = resolve; });
    return { release: () => release(), wait };
}

export function heldRead() {
    const started = gate();
    const finish = gate();
    return {
        started: started.wait,
        release: finish.release,
        async read(uri: vscode.Uri) {
            started.release();
            await finish.wait;
            return readDisk(uri);
        },
    };
}

export function sourcesOf(index: ApplicationIndex, file: string): Record<string, string> {
    return Object.fromEntries(index.fileOf(vscode.Uri.file(file))?.application.sources.map(source => [source.path, source.source]) ?? []);
}
