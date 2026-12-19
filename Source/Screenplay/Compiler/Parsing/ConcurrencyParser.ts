// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { ConcurrencySyntax } from '../Syntax/ConcurrencySyntax';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';
import { withNativeWhitespace } from './SourceLineSplitter';

const dimensionKinds = new Set(['eventSource', 'sourceType', 'streamType', 'streamId']);
const namedDimension = nativePattern(`^(sourceType|streamType|streamId)${dotNetWhitespace}+([A-Za-z_]\\w*)$`);
const eventName = nativePattern('^[A-Z]\\w*$');
const whitespaceAtEnds = new RegExp(`^${dotNetWhitespace}+|${dotNetWhitespace}+$`, 'gu');

export function captureConcurrency(context: ParserContext, line: SourceLine): ConcurrencySyntax | undefined {
    return parseConcurrency(new ParserContext(context.reader.fork(), context.path, context.languages), line, undefined, '');
}

export function parseConcurrency(context: ParserContext, line: SourceLine, existing: ConcurrencySyntax | undefined, command: string): ConcurrencySyntax | undefined {
    if (line.content !== 'concurrency') {
        context.error(DiagnosticCodes.InvalidConcurrencyDeclaration, `Invalid concurrency declaration '${line.content}' - expected 'concurrency'`, locationOf(line));
    } else if (existing !== undefined) {
        context.error(DiagnosticCodes.DuplicateConcurrencyBlock, `Command '${command}' already declares a concurrency block - a command can have at most one`, locationOf(line));
    } else {
        return parseDimensions(context, line);
    }
    context.skipBlock(line.indent, withNativeWhitespace);
    return existing;
}

function parseDimensions(context: ParserContext, line: SourceLine): ConcurrencySyntax {
    const dimensions = new Map<string, string>();
    let eventTypes: string[] | undefined;
    for (let child = context.peekChild(line.indent, withNativeWhitespace); child !== undefined; child = context.peekChild(line.indent, withNativeWhitespace)) {
        context.reader.takeSignificant(withNativeWhitespace);
        const dimension = firstWord(child.content);
        if (dimension === 'events') {
            eventTypes = parseEvents(context, child, eventTypes);
        } else if (dimensionKinds.has(dimension)) {
            parseDimension(context, child, dimension, dimensions);
        } else {
            context.error(DiagnosticCodes.UnknownConcurrencyDimension, `Unexpected '${child.content}' in concurrency block - expected eventSource, sourceType, streamType, streamId or events`, locationOf(child));
            context.skipBlock(child.indent, withNativeWhitespace);
        }
    }
    return { kind: 'ConcurrencySyntax', eventSource: dimensions.has('eventSource'), eventSourceType: dimensions.get('sourceType') ?? null, eventStreamType: dimensions.get('streamType') ?? null, eventStreamId: dimensions.get('streamId') ?? null, eventTypes: eventTypes ?? [], location: locationOf(line) };
}

function parseDimension(context: ParserContext, line: SourceLine, dimension: string, dimensions: Map<string, string>): void {
    const value = dimension === 'eventSource' ? (line.content === dimension ? dimension : undefined) : namedDimension.exec(line.content)?.[2];
    if (value === undefined) {
        invalidDimension(context, line, dimension, dimension === 'eventSource' ? dimension : `${dimension} <Name>`);
    } else if (dimensions.has(dimension)) {
        duplicateDimension(context, line, dimension);
    } else {
        dimensions.set(dimension, value);
    }
}

function parseEvents(context: ParserContext, line: SourceLine, existing: string[] | undefined): string[] | undefined {
    if (existing !== undefined) {
        duplicateDimension(context, line, 'events');
        return existing;
    }
    const names = line.content.slice('events'.length).split(',').map(name => name.replace(whitespaceAtEnds, '')).filter(Boolean);
    if (names.length === 0 || names.some(name => !eventName.test(name))) {
        invalidDimension(context, line, 'events', 'events <EventType>[, <EventType>]*');
        return undefined;
    }
    return names;
}

function invalidDimension(context: ParserContext, line: SourceLine, dimension: string, expected: string): void {
    context.error(DiagnosticCodes.InvalidConcurrencyDimension, `Invalid ${dimension} dimension '${line.content}' - expected '${expected}'`, locationOf(line));
}

function duplicateDimension(context: ParserContext, line: SourceLine, dimension: string): void {
    context.error(DiagnosticCodes.DuplicateConcurrencyDimension, `Duplicate '${dimension}' in concurrency block - each dimension can appear at most once`, locationOf(line));
}
