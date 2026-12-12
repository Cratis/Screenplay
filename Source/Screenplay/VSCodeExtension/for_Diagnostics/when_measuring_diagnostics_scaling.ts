// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { appendFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { completenessDiagnostics, parse } from '@cratis/screenplay-compiler';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { registerDiagnostics } from '../Diagnostics';
import { WorkspaceApplication } from '../WorkspaceApplication';

const editor = vi.hoisted(() => ({ documents: [] as vscode.TextDocument[], diagnostics: [] as vscode.Diagnostic[], codeReads: 0 }));

vi.mock('vscode', async importOriginal => {
    const original = await importOriginal<typeof import('../vscode.stub')>();
    return {
        ...original,
        Range: class extends original.Range {
            constructor(startLine: number, startCharacter: number, endLine: number, endCharacter: number) {
                if ([startLine, startCharacter, endLine, endCharacter].some(value => value < 0)) throw new Error('Invalid negative diagnostic position');
                super(startLine, startCharacter, endLine, endCharacter);
            }
        },
        DiagnosticSeverity: { Error: 0, Warning: 1, Information: 2 },
        DiagnosticTag: { Deprecated: 2 },
        Diagnostic: class {
            source?: string;
            #code: string | number | undefined;
            constructor(readonly range: vscode.Range, readonly message: string, readonly severity: number) {}
            get code() { editor.codeReads++; return this.#code; }
            set code(value: string | number | undefined) { this.#code = value; }
        },
        languages: {
            createDiagnosticCollection: () => ({
                set: (_uri: vscode.Uri, diagnostics: vscode.Diagnostic[]) => { editor.diagnostics = diagnostics; },
                dispose: () => {},
            }),
        },
        window: {
            get visibleTextEditors() { return editor.documents.map(document => ({ document })); },
            onDidChangeVisibleTextEditors: () => ({ dispose: () => {} }),
        },
        workspace: {
            get textDocuments() { return editor.documents; },
            onDidOpenTextDocument: () => ({ dispose: () => {} }),
            onDidChangeTextDocument: () => ({ dispose: () => {} }),
            onDidCloseTextDocument: () => ({ dispose: () => {} }),
        },
    };
});


// Measures the editor diagnostics path: what refreshing the open documents costs as the workspace and the
// number of open documents grow independently. It prints a table only when SCREENPLAY_MEASURE is set;
// otherwise it runs one small shape so the harness stays honest, and asserts on neither time nor counts.
function moduleFile(index: number, slices: number): string {
    return [`module Area${index}`, '  feature Work', ...Array.from({ length: slices }, (_, slice) => [
        `    slice StateChange Rename${index}x${slice}`, `      command Rename${index}x${slice}`,
        '        projectId Uuid identifier', `        produces event Renamed${index}x${slice}`,
        '          projectId Uuid = projectId',
    ]).flat()].join('\n');
}

function openDocuments(application: WorkspaceApplication, files: number, open: number, slices: number): void {
    editor.documents = Array.from({ length: open }, (_, index) => {
        const text = moduleFile(index, slices);
        const lines = text.split('\n');
        return { languageId: 'screenplay', isClosed: false, uri: vscode.Uri.file(`/area${index}.play`), getText: () => text, lineCount: lines.length, lineAt: (line: number) => ({ text: lines[line] }) } as vscode.TextDocument;
    });
    const handlers: (() => void)[] = [];
    const index = {
        fileOf: (uri: vscode.Uri) => ({ application, path: uri.fsPath.slice(1) }),
        onDidChange: (handler: () => void) => { handlers.push(handler); return { dispose: () => {} }; },
    } as unknown as ApplicationIndex;
    for (let at = 0; at < files; at++) application.set(`area${at}.play`, moduleFile(at, slices));
    const start = performance.now();
    registerDiagnostics({ subscriptions: [] } as unknown as vscode.ExtensionContext, index);
    const cold = performance.now() - start;
    const editStart = performance.now();
    application.set('area0.play', moduleFile(0, slices) + '\n    slice StateChange Extra\n      command Extra\n        projectId Uuid identifier');
    handlers.forEach(handler => handler());
    const afterEdit = performance.now() - editStart;
    const warmStart = performance.now();
    handlers.forEach(handler => handler());
    const warm = performance.now() - warmStart;
    if (process.env.SCREENPLAY_MEASURE) appendFileSync(process.env.SCREENPLAY_MEASURE, `MEASURE files=${files} open=${open} slices=${slices} cold=${cold.toFixed(0)}ms afterEdit=${afterEdit.toFixed(0)}ms warm=${warm.toFixed(0)}ms heap=${(process.memoryUsage().heapUsed / 1048576).toFixed(0)}MB\n`);
}

describe('when measuring diagnostics as the workspace and the open documents grow', () => {
    beforeEach(() => { editor.diagnostics = []; editor.documents = []; });
    const shapes = process.env.SCREENPLAY_SHAPES
        ? process.env.SCREENPLAY_SHAPES.split(';').map(shape => shape.split(',').map(Number))
        : process.env.SCREENPLAY_MEASURE
        ? [[10, 1], [10, 10], [10, 30], [40, 1], [40, 10], [40, 30], [160, 1], [160, 10], [160, 30]]
        : [[4, 2]];
    it.each(shapes)('should refresh with %i files and %i open documents', (files, open) => {
        openDocuments(new WorkspaceApplication(), files, Math.min(open, files), 20);
        expect(editor.documents.length).toBeGreaterThan(0);
    }, 300000);
});
