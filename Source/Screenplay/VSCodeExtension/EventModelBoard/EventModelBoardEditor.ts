// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as path from 'node:path';
import * as vscode from 'vscode';
import { logError } from '../Log';
import { BoardToExtensionMessage, BoardViewOptions, ExtensionToBoardMessage } from '../Webview/BoardMessage';
import { BoardRefresh } from './BoardRefresh';
import { HeldApplications } from './boardSources';
import { boardHtml, createNonce } from './boardHtml';
import { ViewOptionsStore } from './ViewOptionsStore';

export const eventModelBoardViewType = 'screenplay.eventModelBoard';

// Opens a .play document on the event model board. It is the default editor for .play files; the text
// stays the source of truth, and the board redraws whenever the application changes - see BoardRefresh.
// The person's view options are kept for them across boards: a change on one board is saved and shown on
// every other open board.
export class EventModelBoardEditor implements vscode.CustomTextEditorProvider {
    readonly #boards = new Set<vscode.Webview>();

    constructor(private readonly extensionUri: vscode.Uri, private readonly viewOptions: ViewOptionsStore, private readonly held?: HeldApplications) {}

    static register(context: vscode.ExtensionContext, held?: HeldApplications): void {
        const provider = new EventModelBoardEditor(context.extensionUri,
            new ViewOptionsStore(context.globalState, () => vscode.workspace.getConfiguration('screenplay.eventModelBoard')), held);
        context.subscriptions.push(vscode.window.registerCustomEditorProvider(
            eventModelBoardViewType, provider, { webviewOptions: { retainContextWhenHidden: true } }));
        context.subscriptions.push(vscode.workspace.onDidChangeConfiguration(event => {
            if (event.affectsConfiguration('screenplay.eventModelBoard.density') || event.affectsConfiguration('screenplay.eventModelBoard.textSize')) {
                provider.broadcastViewOptions();
            }
        }));
    }

    resolveCustomTextEditor(document: vscode.TextDocument, panel: vscode.WebviewPanel): void {
        const out = vscode.Uri.joinPath(this.extensionUri, 'out');
        panel.webview.options = { enableScripts: true, localResourceRoots: [out] };
        panel.webview.html = boardHtml({
            scriptUri: panel.webview.asWebviewUri(vscode.Uri.joinPath(out, 'webview.js')).toString(),
            styleUri: panel.webview.asWebviewUri(vscode.Uri.joinPath(out, 'webview.css')).toString(),
            cspSource: panel.webview.cspSource,
            nonce: createNonce(),
        });

        const board = new BoardRefresh(document, panel.webview, this.held);
        this.#boards.add(panel.webview);
        const received = panel.webview.onDidReceiveMessage((message: BoardToExtensionMessage) => {
            if (message.type === 'ready') {
                void panel.webview.postMessage({ type: 'viewOptions', options: this.viewOptions.options } satisfies ExtensionToBoardMessage);
                board.now();
            } else if (message.type === 'viewOptionsChanged') {
                return this.saveViewOptions(message.options);
            } else if (message.type === 'showSource') {
                const file = message.path === undefined ? document.uri : board.sourceFor(message.path);
                if (file !== undefined) {
                    void showSource(file, message.line);
                }
            }
        });
        panel.onDidDispose(() => {
            this.#boards.delete(panel.webview);
            board.dispose();
            received.dispose();
        });
    }

    private broadcastViewOptions(): void {
        const options = this.viewOptions.options;
        for (const board of this.#boards) {
            void board.postMessage({ type: 'viewOptions', options } satisfies ExtensionToBoardMessage);
        }
    }

    private async saveViewOptions(options: BoardViewOptions): Promise<void> {
        try {
            await this.viewOptions.save(options);
        } catch (error) {
            void vscode.window.showWarningMessage(`Could not save board view options: ${error instanceof Error ? error.message : String(error)}`);
        }
        this.broadcastViewOptions();
    }
}

// Opens the document in the text editor beside the board, at a line when one is given.
export async function showSource(uri: vscode.Uri, line?: number): Promise<void> {
    try {
        const editor = await vscode.window.showTextDocument(uri, { viewColumn: vscode.ViewColumn.Beside });
        if (typeof line === 'number' && Number.isInteger(line) && line > 0) {
            const position = new vscode.Position(Math.max(0, line - 1), 0);
            editor.selection = new vscode.Selection(position, position);
            editor.revealRange(new vscode.Range(position, position), vscode.TextEditorRevealType.InCenter);
        }
    } catch (error) {
        logError(`Could not open ${uri.fsPath}`, error);
        void vscode.window.showWarningMessage(`Could not open ${path.basename(uri.fsPath)}.`);
    }
}
