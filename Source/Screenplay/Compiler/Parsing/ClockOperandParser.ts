// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { ExpressionSyntax } from '../Syntax/Expressions';
import { parseModeledMappingSource } from './ExpressionParser';
import { ParserContext } from './ParserContext';

interface Operand {
    expression: ExpressionSyntax | null;
    text: string;
    position: number;
}

const units = new Set(['day', 'days', 'hour', 'hours', 'minute', 'minutes']);
const isClock = (token: string | undefined): boolean => token === 'today' || token === 'now';
const isSign = (token: string | undefined): boolean => token !== undefined && /^[+-](?:[0-9].*)?$/.test(token);
const startsOffset = (tokens: readonly string[], position: number): boolean => isClock(tokens[position]) && isSign(tokens[position + 1]);
const isAmount = (amount: number): boolean => Number.isSafeInteger(amount) && amount <= 2147483647;
const isUnit = (unit: string): boolean => units.has(unit);
const isAmountPath = (text: string): boolean => /^[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*)?$/.test(text);

// Decisions 0106/0107. Bare today/now stay ordinary names; only an offset or 'date of' gets a new node.
// null means no clock operand; a null expression means a malformed clock operand, already diagnosed.
export function parseClockOperand(context: ParserContext, tokens: readonly string[], position: number, location: SourceLocation, skippedTokenBefore?: (index: number) => string | undefined): Operand | null {
    if (tokens[position] === 'date' && tokens[position + 1] === 'of') return parseDateOf(context, tokens, position + 2, location, skippedTokenBefore);
    return startsOffset(tokens, position) ? parseOffset(context, tokens, position, location, skippedTokenBefore) : null;
}

function parseDateOf(context: ParserContext, tokens: readonly string[], position: number, location: SourceLocation, skippedTokenBefore?: (index: number) => string | undefined): Operand {
    if (position >= tokens.length) {
        context.error(DiagnosticCodes.ExpectedComparisonValue, "Expected an operand after 'date of'", location);
        return { expression: null, text: '', position };
    }
    const operand = startsOffset(tokens, position)
        ? parseOffset(context, tokens, position, location, skippedTokenBefore)
        : { expression: parseModeledMappingSource(tokens[position], location, context), text: tokens[position], position: position + 1 };
    return { expression: operand.expression === null ? null : { kind: 'DateOfExpressionSyntax', operand: operand.expression, location }, text: `date of ${operand.text}`, position: operand.position };
}

function readAmount(tokens: readonly string[], position: number, sign: string, skippedTokenBefore?: (index: number) => string | undefined): { text: string; position: number } {
    const beforeSign = skippedTokenBefore?.(position - 1);
    if (beforeSign !== undefined) return { text: beforeSign, position };
    if (sign.length > 1) return { text: sign.slice(1), position };
    const text = skippedTokenBefore?.(position) ?? tokens[position] ?? '';
    return { text, position: position < tokens.length ? position + 1 : position };
}

function parseOffset(context: ParserContext, tokens: readonly string[], position: number, location: SourceLocation, skippedTokenBefore?: (index: number) => string | undefined): Operand {
    const clock = tokens[position++];
    const sign = tokens[position++];
    const amountToken = readAmount(tokens, position, sign, skippedTokenBefore);
    const amountText = amountToken.text;
    position = amountToken.position;
    const amount = parseLiteral(amountText);
    const path = amount === undefined ? amountText : undefined;
    if (path !== undefined && !isAmountPath(path)) return refuseOffset(context, location, `${clock} ${sign[0]}`, path, position);
    const unit = skippedTokenBefore?.(position) ?? tokens[position] ?? '';
    if (!isUnit(unit)) return refuseOffset(context, location, `${clock} ${sign[0]}`, unit, position);
    const magnitude = amount ?? 1;
    const negative = sign[0] === '-' && magnitude !== 0;
    return {
        expression: { kind: 'ClockOffsetExpressionSyntax', clock, amount: negative ? -magnitude : magnitude, unit, location, ...(path === undefined ? {} : { amountPath: path }) },
        text: `${clock} ${negative ? '-' : '+'} ${path ?? magnitude} ${unit}`, position: position + 1
    };
}

function parseLiteral(text: string): number | undefined {
    if (!/^[0-9]+$/.test(text)) return undefined;
    const amount = Number(text);
    return isAmount(amount) ? amount : undefined;
}

function refuseOffset(context: ParserContext, location: SourceLocation, clockAndSign: string, unexpected: string, position: number): Operand {
    context.error(DiagnosticCodes.UnexpectedTokenInCondition, `Expected a whole number, a command property or a read value, then minutes, hours or days after '${clockAndSign}', got '${unexpected}'.`, location);
    return { expression: null, text: '', position };
}
