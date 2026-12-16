// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { locationOf, SourceLine } from '../Parsing/SourceLine';
import { ValidationRuleSyntax } from '../Syntax/Commands';
import { ResponseFieldSyntax } from '../Syntax/Responses';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { SyntaxNode } from '../Syntax/SyntaxNode';
import { AuthoredLine, LexemeSpan } from './SourceLexemes';

export enum Shape {
    Field,
    Assignment,
    Concept,
    ValidationMessage,
}

interface Column {
    readonly index: number;
    readonly shape: Shape;
}

type Lexeme = (index: number) => string;

const columnIndexes: Record<Shape, (count: number, lexeme: Lexeme) => number | undefined> = {
    [Shape.Field]: () => 1,
    [Shape.Concept]: (count, lexeme) => count >= 4 && lexeme(2) === ':' ? 2 : undefined,
    [Shape.ValidationMessage]: (count, lexeme) => count >= 3 && lexeme(count - 2) === 'message' ? count - 2 : undefined,
    [Shape.Assignment]: (count, lexeme) => count >= 3 && canAlignAssignment(lexeme(0), lexeme(1)) ? 1 : undefined,
};

export function column(content: string, spans: LexemeSpan[], shape: Shape = Shape.Assignment): Column | undefined {
    if (spans.length < 2) return undefined;
    const lexeme = (index: number): string => content.slice(spans[index].start, spans[index].end);
    const index = columnIndexes[shape](spans.length, lexeme);
    return index === undefined ? undefined : { index, shape };
}

// Match the CLI's UTF-16 letter/digit checks, including its rejection of supplementary letters.
const assignmentName = /^[\p{L}@_][\p{L}\p{Nd}@_.-]*$/u;
const surrogate = /[\uD800-\uDFFF]/;

function canAlignAssignment(name: string, operator: string): boolean {
    return operator === '=' && !surrogate.test(name) && assignmentName.test(name);
}

export class ColumnShapes extends ScreenplaySyntaxWalker {
    readonly rows = new Map<number, Shape>();

    constructor(private readonly authored: AuthoredLine[]) { super(); }

    override visitNode(node: SyntaxNode): void {
        const index = node.location.line - 1;
        const line = this.authored[index]?.line;
        if (this.rows.has(index) || !startsLine(line, node)) return;
        const shape = shapeOf(node);
        if (shape !== undefined) this.rows.set(index, shape);
    }
}

function startsLine(line: SourceLine | undefined, node: SyntaxNode): boolean {
    return line !== undefined && locationOf(line).column === node.location.column;
}

const shapes = new Map<SyntaxNode['kind'], Shape>([
    ['ConceptSyntax', Shape.Concept],
    ['PropertySyntax', Shape.Field],
    ['IdentityDetailSyntax', Shape.Field],
    ['EventStreamIdPartSyntax', Shape.Field],
]);

function shapeOf(node: SyntaxNode): Shape | undefined {
    if (node.kind === 'ValidationRuleSyntax') return (node as ValidationRuleSyntax).message != null ? Shape.ValidationMessage : undefined;
    if (node.kind === 'ResponseFieldSyntax') return (node as ResponseFieldSyntax).type != null ? Shape.Field : undefined;
    return shapes.get(node.kind);
}
