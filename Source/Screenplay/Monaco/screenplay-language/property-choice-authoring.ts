// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parsePlacedDocuments, propertyChoiceDefinition } from '@cratis/screenplay-compiler';
import { fenceMap, withoutComment } from './document-context';
import { AuthoringDocument } from './AuthoringDocument';
import { DocumentSymbols } from './symbols';

type WordSpan = { readonly startColumn: number; readonly endColumn: number };

export function propertyChoiceReferenceAt(lines: string[], lineIndex: number, word: WordSpan, symbols?: DocumentSymbols) {
    const member = memberAt(withoutComment(lines[lineIndex] ?? ''), word);
    if (member === undefined || fenceMap(lines)[lineIndex]) return null;
    if (symbols?.authoringPlacementResolved === false) return { target: undefined };

    const current = symbols?.authoringPath ?? 'current.play';
    const documents = [...(symbols?.authoringDocuments ?? []).filter(document => document.path !== current), {
        path: current, source: lines.join('\n'), placement: symbols?.authoringPlacement,
    }].map(document => ({ ...document, placement: document.placement ?? [] }));
    const { value } = parsePlacedDocuments(documents);
    const target = propertyChoiceDefinition(value, { path: current, line: lineIndex + 1, column: word.startColumn }, member);
    return { target: target && declarationWord(target, documents, member === 'query') };
}

function memberAt(line: string, { startColumn, endColumn }: WordSpan) {
    const match = /^\s*choose\s+(?<property>[A-Za-z_]\w*)\s+from\s+query\s+(?<query>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+show\s+(?<show>[A-Za-z_]\w*)\s*$/d.exec(line);
    return (['property', 'query', 'show'] as const).find(key => {
        const span = match?.indices?.groups?.[key];
        return span !== undefined && startColumn > span[0] && endColumn <= span[1] + 1;
    });
}

function declarationWord(target: NonNullable<ReturnType<typeof propertyChoiceDefinition>>, documents: readonly AuthoringDocument[], query: boolean) {
    const header = documents.find(document => document.path === target.location.path)?.source.split(/\r?\n/)[target.location.line - 1] ?? '';
    const prefix = (query ? /^\s*query\s+/ : /^\s*/).exec(header)?.[0];
    if (prefix === undefined || !header.startsWith(target.name, prefix.length)) return undefined;
    return { name: target.name, location: { ...target.location, column: prefix.length + 1 } };
}
