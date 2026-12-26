// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { PropertyMappingSyntax } from '../Syntax/Expressions';
import { ReadsSyntax } from '../Syntax/ReadsSyntax';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { dotNetWhitespace, nativePattern, pattern } from '../Text/patterns';
import { captureReads, isReservedReadsAlias } from './DependencySourceParser';
import { parseQualifiedRoute } from './EventSourceParser';
import { parseMappingSource } from './ExpressionParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

const messageTextPattern = pattern(`^(?:"(${stringBodyPattern})"|(\\$strings\\.\\S+))$`);
const partPattern = pattern('^([a-z_]\\w*)\\s*=\\s*(.+)$');

const optionalReads = nativePattern(`^reads${dotNetWhitespace}+[A-Z]\\w*${dotNetWhitespace}+optional(?:${dotNetWhitespace}|$)`);

const capitalizedAlias = nativePattern(`^reads${dotNetWhitespace}+[A-Z]\\w*${dotNetWhitespace}+as${dotNetWhitespace}+([A-Z]\\w*)(?:${dotNetWhitespace}+by${dotNetWhitespace}+[a-z_]\\w*)?(?:${dotNetWhitespace}+message(?:${dotNetWhitespace}[^\\n]*)?)?$`);

export function parseReads(context: ParserContext, line: SourceLine, canRefuse = false): ReadsSyntax | undefined {
    const clause: { text?: string; reservedAlias?: string } = {};
    const read = captureReads(line, clause);
    if (read === undefined) {
        if (canRefuse) reportInvalidCommandRead(context, line, clause.reservedAlias);
        else context.skipOpaqueBlock(line.indent);
        return undefined;
    }
    let message = canRefuse && clause.text !== undefined ? parseMessage(context, line, clause.text, true) : undefined;
    const parts: PropertyMappingSyntax[] = [];
    let hasBlock = false;
    let scope: Pick<ReadsSyntax, 'stream' | 'allStreams'> | undefined;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (canRefuse && firstWord(child.content) === 'stream') {
            scope = parseReadScope(context, child, scope);
            continue;
        }
        if (child.content !== 'by' || hasBlock || read.by !== null) {
            context.error(DiagnosticCodes.ReadsWithChildren, 'A reads line allows only one by child block, without a single by value.', locationOf(child));
            context.skipBlock(child.indent);
            continue;
        }
        hasBlock = true;
        for (let part = context.peekChild(child.indent); part !== undefined; part = context.peekChild(child.indent)) {
            context.reader.takeSignificant();
            const match = partPattern.exec(part.content);
            if (match === null) {
                context.error(DiagnosticCodes.InvalidReadModelKeyLookup, "A reads by part must be '<part> = <source>'.", locationOf(part));
                context.skipBlock(part.indent);
                continue;
            }
            const offset = part.content.indexOf('=') + 1;
            const sourceOffset = offset + part.content.substring(offset).length - part.content.substring(offset).trimStart().length;
            parts.push({ kind: 'PropertyMappingSyntax', property: match[1], source: parseMappingSource(match[2], { ...locationOf(part), column: part.indent + 1 + sourceOffset }, context.valueContext), location: locationOf(part) });
        }
    }
    if (hasBlock && (parts.length < 2 || new Set(parts.map(part => part.property)).size !== parts.length)) {
        context.error(DiagnosticCodes.InvalidReadModelKeyLookup, 'A reads by block requires at least two distinct named key parts.', locationOf(line));
    }
    if (!canRefuse && clause.text !== undefined) message = parseMessage(context, line, clause.text, false);
    return { ...read, ...(hasBlock ? { byParts: parts } : {}), ...(message === undefined ? {} : { message }), ...scope };
}

function reportInvalidCommandRead(context: ParserContext, line: SourceLine, reservedAlias: string | undefined): void {
    const child = context.peekChild(line.indent);
    if (child !== undefined) {
        context.error(DiagnosticCodes.ReadsWithChildren, 'A reads line allows only one by child block, without a single by value.', locationOf(child));
        context.skipBlock(line.indent);
    }
    if (optionalReads.test(line.content)) {
        context.error(DiagnosticCodes.OptionalReadsNotSupported, 'Optional reads are not yet supported (see #308).', locationOf(line));
        return;
    }
    const expected = reservedAlias === undefined ? expectedRead(line.content) : `'${reservedAlias}' cannot be used as a reads alias`;
    context.error(DiagnosticCodes.InvalidReadsDeclaration, `Invalid reads declaration '${line.content}' - ${expected}`, locationOf(line));
}

function expectedRead(content: string): string {
    const written = capitalizedAlias.exec(content)?.[1];
    if (written === undefined) return "expected 'reads <ReadModel> [as <alias>] [by <value>]'";

    const alias = written[0].toLowerCase() + written.substring(1);
    return `the alias '${written}' must start with a lowercase letter${isReservedReadsAlias(alias) ? '' : `; write '${alias}'`}`;
}

function parseReadScope(context: ParserContext, line: SourceLine, previous: Pick<ReadsSyntax, 'stream' | 'allStreams'> | undefined): Pick<ReadsSyntax, 'stream' | 'allStreams'> {
    if (previous !== undefined) {
        context.error(DiagnosticCodes.InvalidCommandStream, 'A read can declare at most one stream route.', locationOf(line));
        context.skipBlock(line.indent);
        return previous;
    }
    const source = /^stream\s+([A-Za-z_]\w*)$/.exec(line.content);
    if (source === null) {
        const stream = parseQualifiedRoute(context, line);
        return stream === undefined ? {} : { stream };
    }
    const mapping = context.peekChild(line.indent);
    if (mapping !== undefined) {
        context.error(DiagnosticCodes.ReadsWithChildren, 'A source-only read stream does not accept a stream id mapping.', locationOf(mapping));
        context.skipBlock(line.indent);
    }
    return { allStreams: source[1] };
}

function parseMessage(context: ParserContext, line: SourceLine, clause: string, canRefuse: boolean): string | undefined {
    const written = clause.substring('message'.length).trim();
    const text = messageTextPattern.exec(written);
    if (text === null || text[1] === '') {
        context.error(DiagnosticCodes.InvalidReadsMessage, `Invalid reads message '${written}' - expected 'message "<text>"' or 'message $strings.<key>'`, locationOf(line));
        return undefined;
    }
    if (!canRefuse) {
        context.error(DiagnosticCodes.ReadsMessageWithoutRefusal, 'The message on a reads line is never shown: only a command read refuses a missing instance.', locationOf(line));
    }
    return text[1] === undefined ? text[2] : unescapeString(text[1]);
}
