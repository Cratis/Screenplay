// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DeclarationSymbol } from './DeclarationSymbol';
import { declarationHeaders, DeclarationHeader } from './declarations';
import { fenceMap, indentOf } from './document-context';

/** Groups declaration headers by indentation and bounds each symbol by its source block. */
export function declarationSymbols(lines: string[], headers: readonly DeclarationHeader[] = declarationHeaders(lines)): DeclarationSymbol[] {
    const roots: DeclarationSymbol[] = [];
    const parents: DeclarationSymbol[] = [];
    const fenced = fenceMap(lines);
    let lastContent = 0;
    let nextHeader = 0;
    for (const [line, text] of lines.entries()) {
        const content = text.trimStart();
        if (!content) continue;
        const column = indentOf(text);
        if (!fenced[line] && !content.startsWith('//')) {
            while (parents.length && parents.at(-1)!.startColumn >= column) parents.pop()!.endLine = lastContent;
        }
        const header = headers[nextHeader];
        if (header?.line === line) {
            const symbol = { header, startColumn: column, endLine: line, children: [] };
            (parents.at(-1)?.children ?? roots).push(symbol);
            parents.push(symbol);
            nextHeader++;
        }
        lastContent = line;
    }
    for (const parent of parents) parent.endLine = lastContent;
    return roots;
}

const symbolKinds = new Map<string, 'Namespace' | 'Module' | 'Event' | 'Method' | 'Struct'>([
    ['module', 'Namespace'],
    ['feature', 'Module'],
    ['event', 'Event'],
    ['command', 'Method'],
    ['query', 'Method'],
    ['operation', 'Method'],
    ['concept', 'Struct'],
    ['type', 'Struct'],
    ['readmodel', 'Struct'],
]);

/** A symbol kind name shared by VS Code and Monaco. */
export function declarationSymbolKind(keyword: string) {
    return keyword.startsWith('slice ') ? 'Function' : symbolKinds.get(keyword) ?? 'Class';
}
