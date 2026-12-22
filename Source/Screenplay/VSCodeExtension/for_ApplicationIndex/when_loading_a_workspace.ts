// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterAll, beforeAll, describe, expect, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { registerDeclarationSymbols } from '../DeclarationSymbols';

const workspaceFolder = '/repo';
const files = vi.hoisted(() => [
    '/repo/Screenplay/application.play',
    '/repo/Screenplay/Deliveries/deliveries.play',
    '/repo/Other/loose.play',
    '/repo/.ai-work/copy/Screenplay/application.play',
    '/repo/.ai-work/copy/Screenplay/Deliveries/deliveries.play',
    '/repo/node_modules/package/sample.play',
]);
const searches = vi.hoisted(() => [] as { exclude: unknown }[]);
const providers = vi.hoisted(() => ({} as { document?: vscode.DocumentSymbolProvider; workspace?: vscode.WorkspaceSymbolProvider }));
const deliverySource = vi.hoisted(() => [
    'module Shipping',
    '  feature Deliveries',
    '    slice StateChange Dispatch',
    '      command DispatchOrder',
    '        produces OrderDispatched',
    '      event OrderDispatched',
].join('\n'));

vi.mock('vscode', async importOriginal => {
    const stub = await importOriginal<typeof import('../vscode.stub')>();
    const folder = { uri: stub.Uri.file('/repo') };
    const subscribe = () => ({ dispose() {} });
    return {
        ...stub,
        EventEmitter: class { event = subscribe; fire() {} dispose() {} },
        RelativePattern: class { constructor(readonly base: unknown, readonly pattern: string) {} },
        languages: {
            registerDocumentSymbolProvider: (_selector: string, provider: vscode.DocumentSymbolProvider) => { providers.document = provider; return subscribe(); },
            registerWorkspaceSymbolProvider: (provider: vscode.WorkspaceSymbolProvider) => { providers.workspace = provider; return subscribe(); },
        },
        workspace: {
            workspaceFolders: [folder],
            textDocuments: [],
            getWorkspaceFolder: () => folder,
            findFiles: async (_include: unknown, exclude?: unknown) => {
                searches.push({ exclude });
                return files.map(file => stub.Uri.file(file));
            },
            fs: { readFile: async (uri: vscode.Uri) => new TextEncoder().encode(uri.fsPath.endsWith('deliveries.play') ? deliverySource : '') },
            createFileSystemWatcher: () => ({ onDidCreate: subscribe, onDidChange: subscribe, onDidDelete: subscribe, dispose() {} }),
            onDidChangeTextDocument: subscribe,
            onDidOpenTextDocument: subscribe,
            onDidCloseTextDocument: subscribe,
            getConfiguration: () => ({ get: () => undefined }),
            onDidChangeConfiguration: subscribe,
            onDidChangeWorkspaceFolders: subscribe,
        },
    };
});

// A workspace whose model lives in a folder of its own, beside loose files and an agent's scratch copies of
// the same model. Compiling the copies with the model made the editor take minutes to validate one file.
describe('when loading a workspace', () => {
    const index = new ApplicationIndex();
    const fileOf = (file: string) => index.fileOf(vscode.Uri.file(file));

    const subscriptions: vscode.Disposable[] = [];
    const token = { isCancellationRequested: false } as vscode.CancellationToken;

    beforeAll(async () => {
        registerDeclarationSymbols({ subscriptions } as vscode.ExtensionContext, index);
        await index.load();
    });

    afterAll(() => {
        subscriptions.forEach(subscription => subscription.dispose());
        index.dispose();
    });

    it('should let the user\'s files.exclude apply to the search', () => {
        expect(searches.map(search => search.exclude)).toEqual([undefined]);
    });

    it('should root a file in the nearest folder holding an application.play', () => {
        const file = fileOf('/repo/Screenplay/Deliveries/deliveries.play');
        expect(file?.root.fsPath).toBe('/repo/Screenplay');
        expect(file?.path).toBe('Deliveries/deliveries.play');
    });

    it('should hold only the files of that application in it', () => {
        expect([...fileOf('/repo/Screenplay/application.play')!.application.paths].sort()).toEqual(['Deliveries/deliveries.play', 'application.play']);
    });

    it('should nest document symbols and select the declaration names', async () => {
        const provider = providers.document!;
        const document = { uri: vscode.Uri.file('/repo/Screenplay/Deliveries/deliveries.play'), getText: () => deliverySource } as vscode.TextDocument;
        const symbols = await provider.provideDocumentSymbols(document, token) as vscode.DocumentSymbol[];
        const describeSymbol = (symbol: vscode.DocumentSymbol): unknown => [symbol.name, symbol.kind, symbol.children.map(describeSymbol)];
        expect(symbols.map(describeSymbol)).toEqual([
            ['Shipping', vscode.SymbolKind.Namespace, [['Deliveries', vscode.SymbolKind.Module, [['Dispatch', vscode.SymbolKind.Function, [
                ['DispatchOrder', vscode.SymbolKind.Method, []], ['OrderDispatched', vscode.SymbolKind.Event, []],
            ]]]]]],
        ]);
        const command = symbols[0].children[0].children[0].children[0];
        expect(command.selectionRange).toEqual(new vscode.Range(3, 14, 3, 27));
        expect(command.range.end.line).toBe(4);
    });

    it('should search declarations by name without including copies outside the index', async () => {
        const provider = providers.workspace!;
        const matches = await provider.provideWorkspaceSymbols('odisp', token);
        expect(matches?.map(({ name, location }) => [name, location.uri.fsPath, location.range.start])).toEqual([
            ['OrderDispatched', '/repo/Screenplay/Deliveries/deliveries.play', new vscode.Position(5, 12)],
        ]);
    });

    it('should root a file outside every application in the workspace folder', () => {
        const file = fileOf('/repo/Other/loose.play');
        expect(file?.root.fsPath).toBe(workspaceFolder);
        expect(file?.application.paths).toEqual(['Other/loose.play']);
    });
});
