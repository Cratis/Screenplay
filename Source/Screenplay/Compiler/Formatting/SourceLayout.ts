// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { isBlank, SourceLine } from '../Parsing/SourceLine';
import { ApplicationSyntax } from '../Syntax/Structure';
import { column, ColumnShapes, Shape } from './SourceColumns';
import { AuthoredLine, lexemeSpans, trimTrailingWhitespace } from './SourceLexemes';

interface Row {
    readonly line: number;
    readonly indent: number;
    readonly shape: Shape;
    readonly prefixEnd: number;
    readonly suffixStart: number;
}

export function layoutSource(source: string, authored: AuthoredLine[], syntax: ApplicationSyntax): string {
    const shapes = new ColumnShapes(authored);
    shapes.visitApplication(syntax);
    const indentation = new Indentation();
    const rows: Row[] = [];
    const lines = authored.map((entry, index) => layoutLine(entry, indentation, shapes.rows.get(index), rows));
    alignRuns(lines, rows);
    return joinLines(lines, authored, source);
}

function layoutLine({ line, inFence }: AuthoredLine, indentation: Indentation, shape: Shape | undefined, rows: Row[]): string {
    if (inFence) return line.raw;
    if (line.indent === line.raw.length) return '';

    const indent = indentation.spaces(line);
    const spans = lexemeSpans(line.content);
    const mark = column(line.content, spans, shape);
    if (mark !== undefined) {
        rows.push({ line: line.number - 1, indent, shape: mark.shape, prefixEnd: indent + spans[mark.index - 1].end, suffixStart: indent + spans[mark.index].start });
    }
    return ' '.repeat(indent) + trimTrailingWhitespace(line.raw.slice(line.indent));
}

function alignRuns(lines: string[], rows: Row[]): void {
    let index = 0;
    while (index < rows.length) {
        let end = index + 1;
        let width = rows[index].prefixEnd;
        while (end < rows.length && adjacent(rows[end - 1], rows[end])) {
            width = Math.max(width, rows[end].prefixEnd);
            end++;
        }
        for (; index < end; index++) {
            const { line, prefixEnd, suffixStart } = rows[index];
            lines[line] = lines[line].slice(0, prefixEnd) + ' '.repeat(width - prefixEnd + 1) + lines[line].slice(suffixStart);
        }
    }
}

function adjacent(previous: Row, next: Row): boolean {
    return previous.line + 1 === next.line && previous.indent === next.indent && previous.shape === next.shape;
}

function joinLines(lines: string[], authored: AuthoredLine[], source: string): string {
    const finalNewline = source.endsWith('\n');
    const content = collapseBlanks(lines, authored, finalNewline);
    const firstNewline = source.indexOf('\n');
    const separator = source[firstNewline - 1] === '\r' ? '\r\n' : '\n';
    return content.join(separator) + (finalNewline ? separator : '');
}

function collapseBlanks(lines: string[], authored: AuthoredLine[], finalNewline: boolean): string[] {
    const result: string[] = [];
    const count = finalNewline ? lines.length - 1 : lines.length;
    let previousBlank = false;
    for (let index = 0; index < count; index++) {
        const blank = !authored[index].inFence && lines[index] === '';
        if (!blank || !previousBlank) result.push(lines[index]);
        previousBlank = blank;
    }
    if (!finalNewline && previousBlank) result.pop();
    return result;
}

class Indentation {
    readonly #levels = [0];

    spaces(line: SourceLine): number {
        let parent = this.#levels.length - 1;
        while (this.#levels[parent] > line.indent) parent--;
        const depth = this.#levels[parent] === line.indent ? parent : parent + 1;
        if (!isBlank(line)) {
            this.#levels.length = depth;
            this.#levels.push(line.indent);
        }
        return depth * 2;
    }
}
