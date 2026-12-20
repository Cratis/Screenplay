// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { editor, languages } from 'monaco-editor';
import { DeclarationSymbol } from './DeclarationSymbol';
import { declarationSymbolKind, declarationSymbols } from './declaration-symbols';
import { Monaco } from './language';

export function createDocumentSymbolProvider(monaco: Monaco): languages.DocumentSymbolProvider {
    const cache = new WeakMap<editor.ITextModel, { version: number; symbols: languages.DocumentSymbol[] }>();
    return {
        provideDocumentSymbols(model) {
            const version = model.getVersionId();
            const previous = cache.get(model);
            if (previous?.version === version) return previous.symbols;
            const lines = model.getLinesContent();
            const toSymbol = ({ header, startColumn, endLine, children }: DeclarationSymbol): languages.DocumentSymbol => ({
                name: header.name,
                detail: header.keyword,
                kind: monaco.languages.SymbolKind[declarationSymbolKind(header.keyword)],
                tags: [],
                range: new monaco.Range(header.line + 1, startColumn + 1, endLine + 1, lines[endLine].length + 1),
                selectionRange: new monaco.Range(header.line + 1, header.column + 1, header.line + 1, header.column + header.name.length + 1),
                children: children.map(toSymbol),
            });
            const symbols = declarationSymbols(lines).map(toSymbol);
            cache.set(model, { version, symbols });
            return symbols;
        },
    };
}
