// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CompletionEntry } from './completion-items';
import { enclosingHeaders, fenceMap, indentOf } from './document-context';
import { responseAnalysis } from './response-analysis';
import { DocumentSymbols } from './symbols';

const picker = 'Pick a command input from a list query on this toolbar control.';
const entry = (label: string, insertText = label): CompletionEntry => ({ label, insertText, documentation: picker });
const input = /^choose\s+\w*$/;
const query = /^choose\s+\w+\s+from\s+query\s+\w*$/;
const field = /^choose\s+\w+\s+from\s+query\s+([\w.]+)\s+show\s+\w*$/;
const keywords = [
    [/^choose\s+\w+\s+from\s+query\s+[\w.]+\s+\w*$/, 'show'],
    [/^choose\s+\w+\s+from\s+\w*$/, 'query'],
    [/^choose\s+\w+\s+\w*$/, 'from query'],
] as const;

export function propertyChoiceCompletions(lines: string[], line: number, before: string, symbols: DocumentSymbols): CompletionEntry[] | null {
    const text = before.trimStart();
    if (!'choose'.startsWith(text) && !/^choose\s/.test(text)) return null;
    const headers = enclosingHeaders(lines, fenceMap(lines), line, indentOf(before));
    const target = choiceTarget(headers);
    if (target === null) return null;
    if (!/^choose\s/.test(text)) return [entry('choose', 'choose ${1:input} from query ${2:Query} show ${3:field}')];
    if (query.test(text)) return queryEntries(symbols);
    const show = field.exec(text)?.[1];
    if (input.test(text) || show !== undefined) return targetEntries(lines, headers, symbols, target, show);
    return keywords.filter(([pattern]) => pattern.test(text)).map(([, keyword]) => entry(keyword));
}

function choiceTarget(headers: readonly string[]) {
    const host = headers[0] ?? '';
    const item = /^item\s+\w+\s+action\s+([\w.]+)/.exec(host);
    if (item && /^toolbar\b/.test(headers[1] ?? '')) return { command: item[1] };
    const button = /^button\s+(?:\w+|"(?:[^"\\]|\\.)*")\s+title\s+(?:"(?:[^"\\]|\\.)*"|\$strings\.[\w.]+).*?\s+slice\s+([\w.]+)(.*)$/.exec(host);
    return button && !/\bruns\b/.test(button[2]) ? { slice: button[1] } : null;
}

function queryEntries(symbols: DocumentSymbols): CompletionEntry[] {
    const names = symbols.queries.filter(candidate => candidate.returnTypeReference?.isCollection).map(candidate => candidate.name);
    return [...new Set(names)].map(name => entry(name));
}

function targetEntries(lines: string[], headers: readonly string[], symbols: DocumentSymbols, target: NonNullable<ReturnType<typeof choiceTarget>>, show?: string): CompletionEntry[] {
    const analysis = responseAnalysis(lines, symbols.authoringDocuments ?? symbols.authoringSources ?? [], symbols.authoringPlacement, symbols.authoringPath, symbols.authoringPlacementResolved);
    const scope = [...(symbols.authoringPlacement ?? []), ...headers.slice(1).reverse().flatMap(header => {
        const name = /^(?:(?:module|feature)\s+|slice\s+\w+\s+)(\w+)/.exec(header)?.[1];
        return name ? [name] : [];
    })];
    if (show === undefined) {
        return analysis.choiceInputs(target.command !== undefined ? { command: target.command, scope } : { slice: target.slice! }).map(name => entry(name));
    }
    const models = analysis.choiceQueryModels(show, scope);
    return models.length === 1 ? models[0].properties.map(property => entry(property.name)) : [];
}
