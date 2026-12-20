// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { setLogOutput } from '../Log';
import { Emitter } from '../vscode.stub';

const host = vi.hoisted(() => ({
    findFiles: vi.fn(),
    onDidChangeWorkspaceFolders: vi.fn(),
    warning: vi.fn(),
}));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    return {
        ...stub,
        EventEmitter: class extends stub.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            findFiles: host.findFiles,
            fs: { readFile: async () => new TextEncoder().encode('') },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: host.onDidChangeWorkspaceFolders,
        },
        window: { showWarningMessage: host.warning },
    };
});

function pendingSearch() {
    let finish!: (files: vscode.Uri[]) => void;
    let start!: () => void;
    const result = new Promise<vscode.Uri[]>(resolve => { finish = resolve; });
    const started = new Promise<void>(resolve => { start = resolve; });
    host.findFiles.mockImplementationOnce(() => {
        start();
        return result;
    });
    return { started, finish };
}

describe('when reloading a workspace', () => {
    let index: ApplicationIndex;
    let workspaceChanged: Emitter;
    const appendLine = vi.fn();

    beforeEach(() => {
        vi.resetAllMocks();
        workspaceChanged = new Emitter();
        host.onDidChangeWorkspaceFolders.mockImplementation(workspaceChanged.event);
        setLogOutput({ appendLine });
        index = new ApplicationIndex();
    });

    afterEach(() => {
        index.dispose();
        setLogOutput(undefined);
    });

    it.each(['earlier', 'later'])('should publish only the latest load when the stale search finishes %s', async order => {
        const stale = pendingSearch();
        const current = pendingSearch();
        const changed = vi.fn();
        index.onDidChange(changed);
        const root = vscode.Uri.file('/repo/current');

        const first = index.load();
        await stale.started;
        const application = index.applicationAt(root);
        const second = index.load();
        await current.started;

        const finishStale = () => stale.finish(['/repo/stale/application.play', '/repo/loose.play'].map(vscode.Uri.file));
        const finishCurrent = () => current.finish(['/repo/current/application.play', '/repo/current/model.play'].map(vscode.Uri.file));
        if (order === 'earlier') {
            finishStale();
            await first;
            expect(changed).not.toHaveBeenCalled();
            finishCurrent();
        } else {
            finishCurrent();
            await second;
            finishStale();
        }
        await Promise.all([first, second]);

        expect((await application)?.paths).toEqual(['application.play', 'model.play']);
        expect((await index.applicationAt(root))?.paths).toEqual(['application.play', 'model.play']);
        expect(await index.applicationAt(vscode.Uri.file('/repo/stale'))).toBeUndefined();
        expect((await index.applicationAt(vscode.Uri.file('/repo')))?.paths).toEqual([]);
        expect(changed).toHaveBeenCalledTimes(1);
    });

    it('should log and warn once when reloading after a workspace change fails', async () => {
        const error = new Error('search unavailable');
        host.findFiles.mockRejectedValueOnce(error);

        workspaceChanged.fire();

        await vi.waitFor(() => expect(host.warning).toHaveBeenCalledTimes(1));
        expect(appendLine).toHaveBeenCalledExactlyOnceWith(expect.stringContaining(error.message));
    });
});
