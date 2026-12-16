// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import { formatSource } from '@cratis/screenplay-compiler';
import { languageId } from '@cratis/screenplay-language';
import type { ApplicationIndex } from './ApplicationIndex';

export function registerFormatting(context: vscode.ExtensionContext, index?: ApplicationIndex): void {
    context.subscriptions.push(vscode.languages.registerDocumentFormattingEditProvider(languageId, {
        provideDocumentFormattingEdits: document => formatDocument(document, index?.fileOf(document.uri)),
    }));
}

function formatDocument(document: vscode.TextDocument, file: ReturnType<ApplicationIndex['fileOf']>): vscode.TextEdit[] {
    const symbols = file?.application.symbolsExcept(file.path);
    if (symbols?.authoringPlacementResolved === false) return refuse("The file's import placement could not be resolved.");
    const source = document.getText();
    const result = formatSource(source, file?.path ?? document.uri.path, symbols?.authoringPlacement);
    if (!result.success) return refuse(result.reason);
    if (result.text === source) return [];
    const last = document.lineAt(document.lineCount - 1);
    return [vscode.TextEdit.replace(new vscode.Range(0, 0, last.lineNumber, last.text.length), result.text)];
}

function refuse(reason: string): vscode.TextEdit[] {
    vscode.window.setStatusBarMessage(`Screenplay could not format: ${reason}`, 5000);
    return [];
}
