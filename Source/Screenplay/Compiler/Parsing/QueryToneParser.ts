// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ConditionSyntax } from '../Syntax/Conditions';
import type { QueryTone, QueryToneCaseSyntax, QueryToneSyntax } from '../Syntax/QueryTones';
import { pattern } from '../Text/patterns';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { parseCondition } from './ConditionParser';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

const header = pattern('^tone\\s+([a-z_]\\w*)$');
const outcome = pattern(`^(?:(otherwise)\\s+)?(success|warning|danger)\\s+(?:"(${stringBodyPattern})"|(\\$strings\\.\\w+(?:\\.\\w+)*))(?:\\s+when\\s+(.+))?$`);

export function parseQueryTone(context: ParserContext, line: SourceLine): QueryToneSyntax | undefined {
    const match = header.exec(line.content);
    if (match === null) {
        invalid(context, line, "Expected 'tone <name>'");
        context.skipBlock(line.indent);
        return undefined;
    }

    const cases: QueryToneCaseSyntax[] = [];
    const labels = new Map<string, QueryTone>();
    const diagnosticsBefore = context.diagnostics.length;
    let otherwise: QueryToneCaseSyntax | null = null;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (otherwise !== null) {
            invalid(context, child, "The 'otherwise' tone must be last and appear only once");
            context.skipBlock(child.indent);
            continue;
        }
        const toneCase = readChild(context, child, labels);
        if (toneCase === undefined) continue;
        if (toneCase.condition === null) otherwise = toneCase;
        else cases.push(toneCase);
    }

    if (cases.length === 0 && context.diagnostics.length === diagnosticsBefore) {
        invalid(context, line, "A query tone requires at least one case with 'when'");
    }
    return { kind: 'QueryToneSyntax', field: match[1], cases, otherwise, location: locationOf(line) };
}

export function rejectDuplicateQueryTone(context: ParserContext, line: SourceLine): void {
    invalid(context, line, "A query admits only one 'tone' block");
    context.skipBlock(line.indent);
}

function readChild(context: ParserContext, line: SourceLine, labels: Map<string, QueryTone>): QueryToneCaseSyntax | undefined {
    const toneCase = parseCase(context, line);
    const accepted = toneCase !== undefined && rememberLabel(context, line, toneCase, labels);
    rejectNestedBody(context, line);
    return accepted ? toneCase : undefined;
}

function rememberLabel(context: ParserContext, line: SourceLine, toneCase: QueryToneCaseSyntax, labels: Map<string, QueryTone>): boolean {
    const previous = labels.get(toneCase.label);
    if (previous !== undefined && previous !== toneCase.tone) {
        invalid(context, line, `Status label '${toneCase.label}' cannot represent different tones`);
        return false;
    }
    labels.set(toneCase.label, toneCase.tone);
    return true;
}

function rejectNestedBody(context: ParserContext, line: SourceLine): void {
    const nested = context.peekChild(line.indent);
    if (nested === undefined) return;
    invalid(context, nested, 'A query tone case cannot have a body');
    context.skipBlock(line.indent);
}

function parseCase(context: ParserContext, line: SourceLine): QueryToneCaseSyntax | undefined {
    const match = outcome.exec(line.content);
    if (match === null || (match[1] === undefined) === (match[5] === undefined)) {
        invalid(context, line, "Expected '<tone> <label> when <condition>' or 'otherwise <tone> <label>'; use success, warning or danger (Scene), corresponding to positive, caution or critical (Components)");
        return undefined;
    }
    if (match[4] !== undefined) {
        context.error(DiagnosticCodes.LocalizedQueryToneLabelUnsupported, 'Tone words must be literal text in ESM v63; localised tone words are not yet supported', locationOf(line));
        return undefined;
    }
    const label = unescapeString(match[3]);
    if (label.trim().length === 0) {
        invalid(context, line, 'A tone case requires visible status words');
        return undefined;
    }
    const tone = match[2] === 'success' ? 'Success' : match[2] === 'warning' ? 'Warning' : 'Danger';
    if (match[1] !== undefined) return { kind: 'QueryToneCaseSyntax', tone, label, condition: null, location: locationOf(line) };

    const condition = parseCaseCondition(context, line, match[5]);
    return condition === undefined ? undefined : { kind: 'QueryToneCaseSyntax', tone, label, condition, location: locationOf(line) };
}

function parseCaseCondition(context: ParserContext, line: SourceLine, text: string): ConditionSyntax | undefined {
    const temporary = new ParserContext(context.reader, context.path, context.languages);
    temporary.sourceOptions = context.sourceOptions;
    temporary.deferIdentityValidation = true;
    const condition = parseCondition(temporary, text, locationOf(line), true);
    if (condition !== null && temporary.diagnostics.length === 0) {
        return condition;
    }
    invalid(context, line, "Expected a comparison over the query's row in the tone case");
    return undefined;
}

function invalid(context: ParserContext, line: SourceLine, message: string): void {
    context.error(DiagnosticCodes.InvalidQueryTone, message, locationOf(line));
}
