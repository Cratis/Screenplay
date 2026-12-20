// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as path from 'node:path';
import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../../ApplicationIndex';
import { matchesFilesExclude } from '../../FilesExclude';
import { compileForBoard, BoardCompilation } from '../boardSources';

const exclude = { 'legacy/**': true, 'apps/shop/archive': true };
const everyFile = ['application.play', 'model.play', 'legacy/model.play', 'archive/old.play'].map(file => `/repo/apps/shop/${file}`).concat('/repo/legacy/other.play');

vi.mock('vscode', async importOriginal => {
    const original = await importOriginal<typeof import('../../vscode.stub')>();
    const folder = { uri: original.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    return {
        ...original,
        EventEmitter: class extends original.Emitter { dispose() {} },
        RelativePattern: class { constructor(readonly base: { fsPath?: string; uri?: { fsPath: string } }, readonly pattern: string) {} },
        workspace: {
            workspaceFolders: [folder],
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            getConfiguration: () => ({ get: () => exclude }),
            // As VS Code does: the pattern is relative to its base, and so are the exclusions.
            findFiles: vi.fn(async (pattern: { base: { fsPath?: string; uri?: { fsPath: string } }; pattern: string }) => {
                const base = pattern.base.uri?.fsPath ?? pattern.base.fsPath ?? '';
                const prefix = pattern.pattern.slice(0, pattern.pattern.length - '**/*.play'.length);
                return everyFile
                    .filter(file => path.relative(base, file).split(path.sep).join('/').startsWith(prefix) && !path.relative(base, file).startsWith('..'))
                    .filter(file => !matchesFilesExclude(path.relative(base, file).split(path.sep).join('/'), exclude))
                    .map(file => original.Uri.file(file));
            }),
            fs: { stat: vi.fn(), readFile: vi.fn() },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// files.exclude globs are relative to the workspace folder, so the board must read the same files the index does
// when the application is rooted below the workspace folder, whatever folder the search is made from.
describe('when the workspace excludes files below the application', () => {
    let fallback: BoardCompilation;
    let held: BoardCompilation;

    beforeAll(async () => {
        vi.mocked(vscode.workspace.fs.stat).mockImplementation(async uri => {
            if (uri.fsPath !== '/repo/apps/shop/application.play') throw new Error('not found');
            return { type: vscode.FileType.File, ctime: 0, mtime: 0, size: 0 };
        });
        vi.mocked(vscode.workspace.fs.readFile).mockResolvedValue(new TextEncoder().encode(''));
        const document = { uri: Object.assign(vscode.Uri.file('/repo/apps/shop/model.play'), { scheme: 'file' }), getText: () => '' } as unknown as vscode.TextDocument;
        fallback = await compileForBoard(document, { applicationAt: () => Promise.reject(new Error('unavailable')) });
        const index = new ApplicationIndex();
        await index.load();
        held = await compileForBoard(document, index);
        index.dispose();
    });

    it('should leave out the files the workspace excludes', () => [...fallback.files].sort().should.deep.equal(['application.play', 'legacy/model.play', 'model.play']));
    it('should read the same files the index holds', () => [...fallback.files].sort().should.deep.equal([...held.files].sort()));
});
