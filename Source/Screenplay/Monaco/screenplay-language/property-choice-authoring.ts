// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parsePlacedDocuments, propertyChoiceDefinition, propertyChoicePattern } from '@cratis/screenplay-compiler';
import { CompletionEntry } from './completion-items';
import { responseAnalysis } from './response-analysis';
import { enclosingHeaders, fenceMap, indentOf, withoutComment } from './document-context';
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
    const spans = propertyChoicePattern.exec(line)?.indices;
    if (spans === undefined) return undefined;
    return (['property', 'query', 'show'] as const).find((_, index) => {
        const [start, end] = spans[index + 1]!;
        return startColumn > start && endColumn <= end + 1;
    });
}

function declarationWord(target: NonNullable<ReturnType<typeof propertyChoiceDefinition>>, documents: readonly AuthoringDocument[], query: boolean) {
    const header = documents.find(document => document.path === target.location.path)?.source.split(/\r?\n/)[target.location.line - 1] ?? '';
    const prefix = (query ? /^\s*query\s+/ : /^\s*/).exec(header)?.[0];
    if (prefix === undefined || !header.startsWith(target.name, prefix.length)) return undefined;
    return { name: target.name, location: { ...target.location, column: prefix.length + 1 } };
}

const picker = 'Pick a command input from a list query on this toolbar control.';
const entry = (label: string, insertText = label): CompletionEntry => ({ label, insertText, documentation: picker });
// The deepest complete operand determines what to offer for the trailing word.
const choiceProgress = /^(?:(\w+)\s+(?:(from)\s+(?:(query)\s+(?:([\w.]+)\s+(?:(show)\s+)?)?)?)?)?\w*$/;

export function propertyChoiceCompletions(lines: string[], line: number, before: string, symbols: DocumentSymbols): CompletionEntry[] | null {
    const text = before.trimStart();
    const prefix = /^choose\s+/.exec(text);
    if (!prefix && !'choose'.startsWith(text)) return null;
    const headers = enclosingHeaders(lines, fenceMap(lines), line, indentOf(before));
    const target = choiceTarget(headers);
    if (target === null) return null;
    if (!prefix) return [entry('choose', 'choose ${1:input} from query ${2:Query} show ${3:field}')];
    const progress = choiceProgress.exec(text.slice(prefix[0].length));
    if (progress === null) return [];
    const [, input, from, query, sourceQuery, show] = progress;
    if (input === undefined || show !== undefined) return targetEntries(lines, headers, symbols, target, sourceQuery);
    if (sourceQuery !== undefined) return [entry('show')];
    if (query !== undefined) return queryEntries(symbols);
    return [entry(from === undefined ? 'from query' : 'query')];
}

function choiceTarget(headers: readonly string[]) {
    const host = headers[0] ?? '';
    const item = /^item\s+\w+\s+action\s+([\w.]+)/.exec(host);
    if (item && /^toolbar\b/.test(headers[1] ?? '')) return { kind: 'command' as const, reference: item[1] };
    const button = /^button\s+(?:\w+|"(?:[^"\\]|\\.)*")\s+title\s+(?:"(?:[^"\\]|\\.)*"|\$strings\.[\w.]+).*?\s+slice\s+([\w.]+)(.*)$/.exec(host);
    return button && !/\bruns\b/.test(button[2]) ? { kind: 'slice' as const, reference: button[1] } : null;
}

function queryEntries(symbols: DocumentSymbols): CompletionEntry[] {
    const names = symbols.queries.filter(candidate => candidate.returnTypeReference?.isCollection).map(candidate => candidate.name);
    return [...new Set(names)].map(name => entry(name));
}

function targetEntries(lines: string[], headers: readonly string[], symbols: DocumentSymbols, target: NonNullable<ReturnType<typeof choiceTarget>>, show?: string): CompletionEntry[] {
    const analysis = responseAnalysis(lines, symbols.authoringDocuments ?? symbols.authoringSources ?? [], symbols.authoringPlacement, symbols.authoringPath, symbols.authoringPlacementResolved);
    const names = headers.slice(1).reverse().map(header => /^(?:(?:module|feature)\s+|slice\s+\w+\s+)(\w+)/.exec(header)?.[1]);
    const scope = (symbols.authoringPlacement ?? []).concat(names.filter(name => name !== undefined));
    const namesToOffer = analysis.choiceNames(show === undefined ? target.kind : 'query', show ?? target.reference, scope);
    return namesToOffer.map(name => entry(name));
}
