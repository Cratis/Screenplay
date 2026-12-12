// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { compileForBoard, BoardCompilation } from '../boardSources';
import { WorkspaceApplication } from '../../WorkspaceApplication';

const compiler = vi.hoisted(() => ({ calls: 0 }));
vi.mock('@cratis/screenplay-compiler', async importOriginal => {
    const original = await importOriginal<typeof import('@cratis/screenplay-compiler')>();
    return { ...original, compileApplication: (...args: Parameters<typeof original.compileApplication>) => { compiler.calls++; return original.compileApplication(...args); } };
});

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

// Validation compiles the application as the user types; the board opening on it must not read and compile
// the whole application a second time.
describe('when the editor holds the application the board draws', () => {
    const application = new WorkspaceApplication();
    let validationCompiles: number;
    let compilation: BoardCompilation;

    beforeAll(async () => {
        application.set('application.play', 'import "*.play"');
        application.set('facts.play', 'module Facts\n  feature Record\n    slice StateChange RecordFact\n      event FactRecorded');
        application.diagnosticsFor('facts.play');
        validationCompiles = compiler.calls;
        vi.mocked(vscode.workspace.fs.stat).mockImplementation(async uri => {
            if (uri.fsPath !== '/model/application.play') throw new Error('not found');
            return { type: vscode.FileType.File, ctime: 0, mtime: 0, size: 0 };
        });
        const document = { uri: Object.assign(vscode.Uri.file('/model/application.play'), { scheme: 'file' }), getText: () => 'import "*.play"' } as unknown as vscode.TextDocument;
        compilation = await compileForBoard(document, { applicationAt: async root => root.fsPath === '/model' ? application : undefined });
    });

    it('should not search the disk for the files', () => vi.mocked(vscode.workspace.findFiles).mock.calls.should.be.empty);
    it('should compile the application once for validation and the board', () => [validationCompiles, compiler.calls].should.deep.equal([1, 1]));
    it('should draw the held compilation', () => (compilation.result === application.eventModelCompilation()).should.be.true);
    it('should offer the files of the held application', () => [...compilation.files].sort().should.deep.equal(['application.play', 'facts.play']));
});
