// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { type CompletionPlan } from './completion-planner';
import { enclosingHeaders, indentOf } from './document-context';
import { responseAnalysis } from './response-analysis';
import { type DocumentSymbols } from './symbols';

const queryResult = /^query\s+\w+\s*=>\s*(?:observable\s+)?([\w.]+)(?:\[\]|\s+optional)$/;
const operand = /^\s*compute\s+[a-z_]\w*\s*=\s*days\s+from\s+(?:(\w+)\s+to\s+)?(\w*)$/;

export function queryComputedFieldCompletions(lines: string[], fences: boolean[], line: number, before: string, symbols: DocumentSymbols): CompletionPlan | undefined {
    const match = operand.exec(before);
    if (!match) return undefined;
    const [query, ...owners] = enclosingHeaders(lines, fences, line, indentOf(before));
    const modelName = queryResult.exec(query ?? '')?.[1];
    if (modelName === undefined) return undefined;

    const names = owners.reverse().flatMap(header => /^(?:(?:module|feature)\s+|slice\s+\w+\s+)(\w+)/.exec(header)?.slice(1) ?? []);
    const scope = [...(symbols.authoringPlacement ?? []), ...names].join('.');
    const { readModels } = responseAnalysis(lines, symbols.authoringDocuments ?? symbols.authoringSources ?? [], symbols.authoringPlacement, symbols.authoringPath, symbols.authoringPlacementResolved);
    const candidates = readModels.filter(({ model, scope }) => model.name === modelName || [...scope, model.name].join('.') === modelName);
    const local = candidates.filter(candidate => candidate.scope.join('.') === scope);
    const matches = local.length > 0 ? local : candidates;
    const dates = new Set(['Date', ...symbols.concepts.filter(concept => concept.primitive === 'Date').map(concept => concept.name)]);
    const fields = matches.length === 1 ? matches[0].model.properties
        .filter(property => property.name !== 'today' && !property.type.isCollection && dates.has(property.type.name))
        .map(property => ({ label: property.name, insertText: property.name, documentation: 'A scalar Date field from this query’s read model.' })) : [];
    if (match[1] !== 'today') fields.push({ label: 'today', insertText: 'today', documentation: 'The current date in the query calendar.' });
    return { kind: 'entries', replaceLength: match[2].length, entries: fields.filter(entry => entry.label.startsWith(match[2])) };
}

export function admitsDayDifference(header: string | undefined): boolean {
    return queryResult.test(header ?? '');
}
