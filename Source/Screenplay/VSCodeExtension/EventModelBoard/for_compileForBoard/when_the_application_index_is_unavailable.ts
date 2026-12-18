// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { compileForBoard, BoardCompilation } from '../boardSources';

vi.mock('vscode', async importOriginal => {
    const original = await importOriginal<typeof import('vscode')>();
    return {
        ...original,
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        workspace: {
            ...original.workspace,
            textDocuments: [],
            findFiles: vi.fn(),
            fs: { ...original.workspace.fs, stat: vi.fn(), readFile: vi.fn() },
        },
    };
});

// The index failing on an unrelated file must not keep a healthy folder application from opening its board.
describe('when the application index is unavailable for the board', () => {
    let compilation: BoardCompilation;
    let searches: number;

    beforeAll(async () => {
        vi.mocked(vscode.workspace.fs.stat).mockImplementation(async uri => {
            if (uri.fsPath !== '/model/application.play') throw new Error('not found');
            return { type: vscode.FileType.File, ctime: 0, mtime: 0, size: 0 };
        });
        vi.mocked(vscode.workspace.findFiles).mockResolvedValue([vscode.Uri.file('/model/application.play')]);
        vi.mocked(vscode.workspace.fs.readFile).mockResolvedValue(new TextEncoder().encode('import "*.play"'));
        const document = { uri: Object.assign(vscode.Uri.file('/model/application.play'), { scheme: 'file' }), getText: () => 'import "*.play"' } as unknown as vscode.TextDocument;
        compilation = await compileForBoard(document, { applicationAt: () => Promise.reject(new Error('could not read a file')) });
        searches = vi.mocked(vscode.workspace.findFiles).mock.calls.length;
    });

    it('should read the folder of the application', () => searches.should.equal(1));
    it('should draw the application of the folder', () => [compilation.name, [...compilation.files]].should.deep.equal(['model', ['application.play']]));
});
