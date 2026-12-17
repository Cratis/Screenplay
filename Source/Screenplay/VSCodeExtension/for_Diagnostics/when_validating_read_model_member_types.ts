// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { diagnosticCodeValue } from '../DiagnosticCode';
import { registerDiagnostics } from '../Diagnostics';
import { WorkspaceApplication } from '../WorkspaceApplication';

const editor = vi.hoisted(() => ({ documents: [] as vscode.TextDocument[], diagnostics: [] as vscode.Diagnostic[] }));

vi.mock('vscode', async importOriginal => ({
    ...await importOriginal<typeof import('../vscode.stub')>(),
    DiagnosticSeverity: { Error: 0, Warning: 1, Information: 2 },
    DiagnosticTag: { Deprecated: 2 },
    Diagnostic: class {
        code?: vscode.Diagnostic['code'];
        constructor(readonly range: vscode.Range, readonly message: string, readonly severity: number) {}
    },
    languages: {
        createDiagnosticCollection: () => ({ set: (_uri: vscode.Uri, diagnostics: vscode.Diagnostic[]) => { editor.diagnostics = diagnostics; }, dispose: () => {} }),
    },
    workspace: {
        get textDocuments() { return editor.documents; },
        onDidOpenTextDocument: () => ({ dispose: () => {} }),
        onDidChangeTextDocument: () => ({ dispose: () => {} }),
        onDidCloseTextDocument: () => ({ dispose: () => {} }),
    },
}));

const source = 'module M\n  feature F\n    slice StateView View\n      readmodel Parent\n        child Child[]\n      readmodel Child\n        value String';
const message = "Read model 'Parent' member 'child' references unsupported type 'Child'. Use a primitive, concept or top-level 'type'; read-model shapes and slice-local 'type' declarations are not member types.";

function refresh(text: string, application?: WorkspaceApplication): void {
    const lines = text.split('\n');
    editor.documents = [{
        languageId: 'screenplay', isClosed: false, uri: vscode.Uri.file('/model.play'),
        getText: () => text, lineCount: lines.length, lineAt: (index: number) => ({ text: lines[index] }),
    } as vscode.TextDocument];
    const index = {
        fileOf: () => application ? { application, path: 'model.play' } : undefined,
        onDidChange: () => ({ dispose: () => {} }),
    } as unknown as ApplicationIndex;
    registerDiagnostics({ subscriptions: [] } as unknown as vscode.ExtensionContext, index);
}

describe('when validating read-model member types in VS Code', () => {
    beforeEach(() => { editor.documents = []; editor.diagnostics = []; });

    it('should expose the native local error at the member', () => {
        refresh(source);
        const diagnostics = editor.diagnostics.filter(diagnostic => diagnostic.range.start.line === 4);
        diagnostics.map(diagnostic => [diagnosticCodeValue(diagnostic.code), diagnostic.severity, diagnostic.message, diagnostic.range.start.character]).should.deep.equal([
            ['PLAY0273', vscode.DiagnosticSeverity.Error, message, 14],
        ]);
    });
    it('should not reject an undeclared member type', () => {
        refresh(source.split('\n').slice(0, 5).join('\n'));
        editor.diagnostics.filter(diagnostic => diagnosticCodeValue(diagnostic.code) === 'PLAY0273').should.be.empty;
    });
    it('should not reject a member referencing a skipped slice-local type locally or after assembly', () => {
        const text = source.replace('readmodel Child', 'type Child');
        refresh(text);
        editor.diagnostics.filter(diagnostic => diagnosticCodeValue(diagnostic.code) === 'PLAY0273').should.be.empty;
        const application = new WorkspaceApplication();
        application.set('model.play', text);
        refresh(text, application);
        editor.diagnostics.filter(diagnostic => diagnosticCodeValue(diagnostic.code) === 'PLAY0273').should.be.empty;
    });
    it('should deduplicate the same assembled compiler and language diagnostic', () => {
        const application = new WorkspaceApplication();
        application.set('model.play', source);
        application.diagnosticsFor('model.play').map(diagnostic => [diagnostic.code, diagnostic.severity, diagnostic.message, diagnostic.location]).should.deep.equal([
            ['PLAY0273', 'error', message, { line: 5, column: 15, path: 'model.play' }],
        ]);
        refresh(source, application);
        editor.diagnostics.filter(diagnostic => diagnostic.range.start.line === 4).map(diagnostic => [diagnosticCodeValue(diagnostic.code), diagnostic.message]).should.deep.equal([['PLAY0273', message]]);
    });
    it('should resolve reusable types from the assembled workspace', () => {
        const application = new WorkspaceApplication();
        application.set('values.play', 'type Child\n  value String');
        application.set('model.play', source);
        refresh(source, application);
        editor.diagnostics.filter(diagnostic => diagnosticCodeValue(diagnostic.code) === 'PLAY0273' || diagnosticCodeValue(diagnostic.code) === 'PLAY0165').should.be.empty;
    });
});
