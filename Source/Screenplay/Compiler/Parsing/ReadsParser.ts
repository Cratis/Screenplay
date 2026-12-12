// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { PropertyMappingSyntax } from '../Syntax/Expressions';
import type { CommandStreamSyntax } from '../Syntax/EventSources';
import { ReadsSyntax } from '../Syntax/ReadsSyntax';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { pattern } from '../Text/patterns';
import { captureReads } from './DependencySourceParser';
import { parseQualifiedRoute } from './EventSourceParser';
import { parseMappingSource } from './ExpressionParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

const messageTextPattern = pattern(`^(?:"(${stringBodyPattern})"|(\\$strings\\.\\S+))$`);
const partPattern = pattern('^([a-z_]\\w*)\\s*=\\s*(.+)$');

export function parseReads(context: ParserContext, line: SourceLine, canRefuse = false): ReadsSyntax | undefined {
    const clause: { text?: string } = {};
    const read = captureReads(line, clause);
    if (read === undefined) {
        context.skipOpaqueBlock(line.indent);
        return undefined;
    }
    const parts: PropertyMappingSyntax[] = [];
    let hasBlock = false;
    let stream: CommandStreamSyntax | undefined;
    let allStreams: string | undefined;
    let hasStream = false;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (canRefuse && firstWord(child.content) === 'stream') {
            if (hasStream) {
                context.error(DiagnosticCodes.InvalidCommandStream, 'A read can declare at most one stream route.', locationOf(child));
                context.skipBlock(child.indent);
                continue;
            }
            hasStream = true;
            const source = /^stream\s+([A-Za-z_]\w*)$/.exec(child.content);
            if (source === null) stream = parseQualifiedRoute(context, child);
            else {
                allStreams = source[1];
                const mapping = context.peekChild(child.indent);
                if (mapping !== undefined) {
                    context.error(DiagnosticCodes.ReadsWithChildren, 'A source-only read stream does not accept a stream id mapping.', locationOf(mapping));
                    context.skipBlock(child.indent);
                }
            }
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
    const message = clause.text === undefined ? undefined : parseMessage(context, line, clause.text, canRefuse);
    return { ...read, ...(hasBlock ? { byParts: parts } : {}), ...(message === undefined ? {} : { message }),
        ...(stream === undefined ? {} : { stream }), ...(allStreams === undefined ? {} : { allStreams }) };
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
