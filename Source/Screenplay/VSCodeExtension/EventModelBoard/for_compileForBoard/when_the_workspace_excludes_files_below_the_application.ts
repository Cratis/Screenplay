// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { compileForBoard, BoardCompilation } from '../boardSources';

vi.mock('vscode', async importOriginal => {
    const original = await importOriginal<typeof import('vscode')>();
    const folder = { uri: original.Uri.file('/repo') };
    return {
        ...original,
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            ...original.workspace,
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            getConfiguration: () => ({ get: () => ({ 'apps/shop/legacy': true }) }),
            findFiles: vi.fn(),
            fs: { ...original.workspace.fs, stat: vi.fn(), readFile: vi.fn() },
        },
    };
});

// files.exclude globs are relative to the workspace folder, so the board must read the same files the index does
// when the application is rooted below the workspace folder.
describe('when the workspace excludes files below the application', () => {
    let compilation: BoardCompilation;

    beforeAll(async () => {
        vi.mocked(vscode.workspace.fs.stat).mockImplementation(async uri => {
            if (uri.fsPath !== '/repo/apps/shop/application.play') throw new Error('not found');
            return { type: vscode.FileType.File, ctime: 0, mtime: 0, size: 0 };
        });
        vi.mocked(vscode.workspace.findFiles).mockResolvedValue(
            ['application.play', 'model.play', 'legacy/old.play'].map(file => vscode.Uri.file(`/repo/apps/shop/${file}`)));
        vi.mocked(vscode.workspace.fs.readFile).mockResolvedValue(new TextEncoder().encode(''));
        const document = { uri: Object.assign(vscode.Uri.file('/repo/apps/shop/model.play'), { scheme: 'file' }), getText: () => '' } as unknown as vscode.TextDocument;
        compilation = await compileForBoard(document, { applicationAt: () => Promise.reject(new Error('unavailable')) });
    });

    it('should leave out the files the workspace excludes', () => [...compilation.files].sort().should.deep.equal(['application.play', 'model.play']));
});
