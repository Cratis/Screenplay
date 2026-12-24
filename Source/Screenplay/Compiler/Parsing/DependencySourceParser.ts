// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ReadsSyntax, ReducerRuleSyntax, ReducerSyntax } from '../Syntax/DependencySources';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import { parseDescription } from './DescriptionParser';
import { ObserverFilterSyntax } from '../Syntax/ObserverFilterSyntax';
import { parseObserverFilter } from './ObserverFilterParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

export function isReservedReadsAlias(alias: string | undefined): boolean {
    return alias === 'as' || alias === 'by' || alias === 'reads';
}

// Reference-only capture does not change the committed parser's diagnostics or opaque-block skipping.
// Fork before reading a body: code, malformed operands and unsupported realization stay opaque.
export function captureReads(line: SourceLine, messageClause?: { text?: string; reservedAlias?: string }): ReadsSyntax | undefined {
    const match = nativePattern(`^reads${dotNetWhitespace}+([A-Z]\\w*)(?:${dotNetWhitespace}+as${dotNetWhitespace}+([a-z_]\\w*))?(?:${dotNetWhitespace}+by${dotNetWhitespace}+([a-z_]\\w*))?(?:${dotNetWhitespace}+(message(?:${dotNetWhitespace}[^\\n]*)?))?$`).exec(line.content);
    if (match === null) return undefined;
    if (isReservedReadsAlias(match[2])) {
        if (messageClause !== undefined) messageClause.reservedAlias = match[2];
        return undefined;
    }
    if (messageClause !== undefined && match[4] !== undefined) messageClause.text = match[4];
    return { kind: 'ReadsSyntax', readModel: match[1], alias: match[2] ?? null, by: match[3] ?? null, location: locationOf(line) };
}

function fork(context: ParserContext): ParserContext {
    return new ParserContext(context.reader.fork(), context.path, context.languages);
}

export { captureConcurrency } from './ConcurrencyParser';

export function captureReducer(context: ParserContext, line: SourceLine): ReducerSyntax {
    const match = nativePattern(`^reducer${dotNetWhitespace}+([A-Za-z_]\\w*)${dotNetWhitespace}*=>${dotNetWhitespace}*([A-Za-z_]\\w*)$`).exec(line.content);
    const body = fork(context);
    const rules: ReducerRuleSyntax[] = [];
    let from: ObserverFilterSyntax | null = null;
    for (let child = body.peekChild(line.indent); child !== undefined; child = body.peekChild(line.indent)) {
        body.reader.takeSignificant();
        if (firstWord(child.content) === 'description') {
            // Descriptions consume only their fenced text, never the following descendants. Diagnostics
            // stay on the fork, so reference capture does not change the committed parser's behavior.
            parseDescription(body, child, null, 'Reducer');
            continue;
        }
        if (firstWord(child.content) === 'from') {
            from = parseObserverFilter(body, child, from);
            continue;
        }
        const rule = nativePattern(`^on${dotNetWhitespace}+([A-Z]\\w*)$`).exec(child.content);
        if (rule !== null) rules.push({ kind: 'ReducerRuleSyntax', event: rule[1], file: null, code: null, description: null, location: locationOf(child) });
        body.skipOpaqueBlock(child.indent);
    }
    for (const diagnostic of body.diagnostics.filter(diagnostic => diagnostic.code === DiagnosticCodes.InvalidObserverFilter))
        context.error(diagnostic.code, diagnostic.message, diagnostic.location);
    return { kind: 'ReducerSyntax', from, name: match?.[1] ?? '', readModel: match?.[2] ?? '', rules, description: null, location: locationOf(line) };
}
