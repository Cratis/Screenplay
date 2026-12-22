// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { compileApplication } from '../Files/PlayApplicationAssembly';
import { normalizePlayPath } from '../Files/PlayGlob';
import { agentOperationCatalog, recommendedAgentToolMaximum, resolveAgentOperation, type AgentOperationTarget } from '../Parsing/AgentOperationCatalog';
import { isAgentOperationReference } from '../Parsing/AgentsParser';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { QuickFixEdit, QuickFixOptions } from './QuickFixes';

export interface AgentsSuggestion {
    readonly title: string;
    readonly edit: QuickFixEdit;
}

type ApplicationOptions = Pick<QuickFixOptions, 'path' | 'documents' | 'placement'>;

/** Suggests an allowlist at application scope, using all supplied documents and the current buffer. */
export function suggestAgents(source: string, options: ApplicationOptions = {}): AgentsSuggestion | undefined {
    const application = applicationWithoutAgents(source, options);
    if (application === undefined) return undefined;
    const entries = suggestedQueries(application);
    if (entries.length === 0) return undefined;

    const lines = entries.flatMap(({ reference, name }) => [`  query ${reference}`, '    scope read', `    description "Read ${toWords(name)}."`]);
    const title = 'Insert suggested read-only agents block';
    const warning = entries.some(({ authorized }) => !authorized) ? ' (any token holder can call queries without authorize)' : '';
    return { title: title + warning, edit: appendBlock(source, ['agents', '  tokens personal', ...lines]) };
}

function applicationWithoutAgents(source: string, { path, documents, placement }: ApplicationOptions): ApplicationSyntax | undefined {
    if (placement?.length) return undefined;
    if (documents !== undefined && path === undefined) return undefined;
    const destination = normalizePlayPath(path ?? 'application.play');
    const compilation = compileApplication(new Map(documents).set(destination, source));
    if (!compilation.success || compilation.value.agents != null) return undefined;
    return compilation.documents.find(document => document.path === destination)?.placement.length === 0 ? compilation.value : undefined;
}

function suggestedQueries(application: ApplicationSyntax) {
    const queries = agentOperationCatalog(application).filter(target => target.kind === 'Query');
    const candidates = queries.filter(target => !target.global && !target.performed)
        .sort((left, right) => left.name < right.name ? -1 : left.name > right.name ? 1 : 0);
    const entries = [];
    for (const candidate of candidates) {
        const name = candidate.name.split('.').at(-1)!;
        const reference = uniqueReference(queries, candidate.name, name);
        if (reference === undefined) continue;
        entries.push({ reference, name, authorized: candidate.authorized });
        if (entries.length === recommendedAgentToolMaximum) break;
    }
    return entries;
}

function uniqueReference(queries: readonly AgentOperationTarget[], path: string, name: string): string | undefined {
    const matches = resolveAgentOperation(queries, 'Query', name);
    const reference = matches.length === 1 ? name : path;
    if (!isAgentOperationReference.test(reference)) return undefined;
    // A fully qualified path can still be ambiguous under suffix resolution.
    return matches.length === 1 || resolveAgentOperation(matches, 'Query', path).length === 1 ? reference : undefined;
}

function appendBlock(source: string, lines: readonly string[]): QuickFixEdit {
    const newline = source.match(/\r?\n/)?.[0] ?? '\n';
    const padding = source.length === 0 || source.endsWith(newline + newline) ? '' : source.endsWith(newline) ? newline : newline + newline;
    return { start: source.length, length: 0, text: padding + lines.join(newline) + newline };
}

// Match Stage's starting descriptions, including acronyms and underscore-separated words.
function toWords(name: string): string {
    return name.split('_').filter(Boolean).map(word => word
        .replace(/(?<=[^A-Z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])/g, ' ')).join(' ').toLowerCase();
}
