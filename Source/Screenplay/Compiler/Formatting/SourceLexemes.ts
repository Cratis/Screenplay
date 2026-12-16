// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { isClosingFence } from '../Parsing/CodeBlockParser';
import { SourceLine } from '../Parsing/SourceLine';
import { commentStart, splitLines } from '../Parsing/SourceLineSplitter';
import { dotNetWhitespace } from '../Text/patterns';

export interface AuthoredLine {
    readonly line: SourceLine;
    readonly inFence: boolean;
}

export interface LexemeSpan {
    readonly start: number;
    readonly end: number;
}

const whitespace = new RegExp(dotNetWhitespace, 'u');
const trailingWhitespace = new RegExp(`${dotNetWhitespace}+$`, 'u');

export function trimTrailingWhitespace(text: string): string {
    return text.replace(trailingWhitespace, '');
}

export function authoredLines(source: string): AuthoredLine[] {
    let inFence = false;
    return splitLines(source).map(line => {
        const opening = !inFence && line.content.startsWith('```');
        const result = { line, inFence: inFence || opening };
        if (opening) inFence = true;
        else if (isClosingFence(line)) inFence = false;
        return result;
    });
}

// Deliberately stricter than parser tokens: an unseparated sequence must stay together.
export function lexemeSpans(content: string): LexemeSpan[] {
    const spans: LexemeSpan[] = [];
    let index = 0;
    while (index < content.length) {
        if (whitespace.test(content[index])) {
            index++;
            continue;
        }
        const start = index;
        index = endOfLexeme(content, start);
        spans.push({ start, end: index });
    }
    return spans;
}

function endOfLexeme(content: string, index: number): number {
    do {
        const current = content[index++];
        if (current === '"' || current === '`') index = endOfLiteral(content, current, index);
    } while (index < content.length && !whitespace.test(content[index]));
    return index;
}

function endOfLiteral(content: string, delimiter: string, index: number): number {
    const quoted = delimiter === '"';
    while (index < content.length) {
        const current = content[index++];
        if (current === delimiter) return index;
        if (quoted && current === '\\') index++;
    }
    return Math.min(index, content.length);
}

export function sameTokens(before: AuthoredLine[], after: AuthoredLine[]): boolean {
    const next = tokens(after);
    for (const token of tokens(before)) {
        const candidate = next.next();
        if (candidate.done || candidate.value !== token) return false;
    }
    return next.next().done === true;
}

function* tokens(lines: AuthoredLine[]): Generator<string, void> {
    for (const { line, inFence } of lines) {
        if (inFence) {
            yield line.raw;
            continue;
        }
        for (const span of lexemeSpans(line.content)) yield line.content.slice(span.start, span.end);
        const raw = line.raw.slice(line.indent);
        const comment = commentStart(raw);
        if (comment >= 0) yield trimTrailingWhitespace(raw.slice(comment));
    }
}
