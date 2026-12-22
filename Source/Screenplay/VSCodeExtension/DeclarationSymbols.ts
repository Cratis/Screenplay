// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import { DeclarationSymbol, declarationSymbolKind, declarationSymbols, languageId } from '@cratis/screenplay-language';
import { ApplicationIndex } from './ApplicationIndex';
import { documentHeaders } from './DocumentHeaders';

export function registerDeclarationSymbols(context: vscode.ExtensionContext, index: ApplicationIndex): void {
    context.subscriptions.push(
        vscode.languages.registerDocumentSymbolProvider(languageId, {
            provideDocumentSymbols(document) {
                const text = document.getText();
                const lines = text.split(/\r?\n/);
                const file = index.fileOf(document.uri);
                const headers = file?.application.headersFor({ path: file.path, source: text }) ?? documentHeaders(document, lines);
                return declarationSymbols(lines, headers).map(symbol => toDocumentSymbol(symbol, lines));
            },
        }),
        vscode.languages.registerWorkspaceSymbolProvider({
            async provideWorkspaceSymbols(query, token) {
                const letters = [...query.toLowerCase()];
                const declarations = await index.workspaceDeclarations(name => matchesQuery(name, letters), token);
                return declarations.map(({ name, keyword, line, column, uri, path }) => new vscode.SymbolInformation(
                    name, vscode.SymbolKind[declarationSymbolKind(keyword)], path,
                    new vscode.Location(uri, new vscode.Range(line, column, line, column + name.length)),
                ));
            },
        }),
    );
}

function toDocumentSymbol({ header, startColumn, endLine, children }: DeclarationSymbol, lines: readonly string[]): vscode.DocumentSymbol {
    const symbol = new vscode.DocumentSymbol(
        header.name, header.keyword, vscode.SymbolKind[declarationSymbolKind(header.keyword)],
        new vscode.Range(header.line, startColumn, endLine, lines[endLine].length),
        new vscode.Range(header.line, header.column, header.line, header.column + header.name.length),
    );
    symbol.children = children.map(child => toDocumentSymbol(child, lines));
    return symbol;
}

function matchesQuery(name: string, letters: readonly string[]): boolean {
    const candidate = name.toLowerCase();
    let offset = 0;
    for (const letter of letters) {
        const match = candidate.indexOf(letter, offset);
        if (match < 0) return false;
        offset = match + letter.length;
    }
    return true;
}
