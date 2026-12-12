// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { indentedRequirementMessage } from '../Diagnostics/DiagnosticGuidance';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { ComparisonOperator, ConditionSyntax } from '../Syntax/Conditions';
import { ExpressionSyntax } from '../Syntax/Expressions';
import { parseClockOperand } from './ClockOperandParser';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import { stringBodyPattern } from '../Text/StringLiteral';
import { parseModeledMappingSource as parseMappingSource } from './ExpressionParser';
import { warnOnHostLanguageFragment } from './HostLanguageFragments';
import { ParserContext } from './ParserContext';
import { ConditionDepthBudget } from './ConditionDepthBudget';

const operators: Record<string, ComparisonOperator> = { '==': 'Equal', '!=': 'NotEqual', '>': 'GreaterThan', '>=': 'GreaterThanOrEqual', '<': 'LessThan', '<=': 'LessThanOrEqual', contains: 'Contains', 'starts with': 'StartsWith' };
const nonWhitespace = new RegExp(`[^${dotNetWhitespace.slice(1, -1)}]`, 'u');

// The existing C# condition grammar: comparisons, left-associative and/or, and grouped conditions.
// Previously omitted Legacy operands gain structure, not new parser diagnostics.
export function parseCondition(context: ParserContext, text: string, location: SourceLocation, options: boolean | { requirementContext?: ParserContext; arithmetic: boolean; strict?: boolean } = false): ConditionSyntax | null {
    const strict = options === true || (typeof options === 'object' && options.strict === true);
    const requirementContext = typeof options === 'object' ? options.requirementContext : undefined;
    const arithmetic = typeof options === 'object' && options.arithmetic;
    const budgetContext = requirementContext ?? context;
    const budget = new ConditionDepthBudget(budgetContext, location);
    const clockContext = context;
    if (!strict) context = context.valueContext;
    const regex = conditionPattern(context, strict);
    if (strict) {
        const unsupported = text.replace(regex, '').replace(new RegExp(dotNetWhitespace, 'gu'), '');
        if (unsupported.length > 0) {
            context.error(DiagnosticCodes.UnsupportedActionConditionOperand, `Guarded action conditions contain unsupported character '${unsupported[0]}'`, location);
            return null;
        }
    }
    if (!strict) warnOnHostLanguageFragment(context, text, location);
    const { tokens, skippedTokenBefore } = tokenizeComparison(regex, text, !strict && context.sourceOptions.numericMode !== 'exact');
    let position = 0;
    let malformedOperand = false;
    const refuseOperand = (code: string, message: string): null => {
        malformedOperand = true;
        budgetContext.error(code, message, location);
        return null;
    };
    const operand = (missingCode: string, missingMessage: string): { text: string; expression: ExpressionSyntax | null } | null => {
        const clock = parseClockOperand(clockContext, tokens, position, location, skippedTokenBefore);
        if (clock !== null) {
            position = clock.position;
            if (clock.expression === null) {
                malformedOperand = true;
                return null;
            }
            return clock;
        }
        const text = tokens[position++];
        if (arithmetic && text === undefined) return refuseOperand(missingCode, missingMessage);
        if (strict && text === undefined) {
            context.error(missingCode, missingMessage, location);
            return null;
        }
        return { text, expression: null };
    };
    const isSign = (token: string): token is '+' | '-' => token === '+' || token === '-';
    const arithmeticOperand = (left: string, start: number): ExpressionSyntax | null => {
        let expression = parseMappingSource(left, location, context);
        let operator = tokens[position];
        while (isSign(operator)) {
            const next = tokens[position + 1];
            if (skippedTokenBefore?.(start) !== undefined || skippedTokenBefore?.(position) !== undefined || skippedTokenBefore?.(position + 1) !== undefined || next === undefined ||
                isSign(next) || next === '(' || next === ')' || Object.hasOwn(operators, next) || (next === 'starts' && tokens[position + 2] === 'with')) {
                return refuseOperand(DiagnosticCodes.ExpectedComparisonValue, `Expected a numeric operand after '${operator}' on the left of the comparison.`);
            }
            position += 2;
            const previous = expression;
            const right = parseMappingSource(next, location, context);
            const sign = operator;
            const combined = budget.build<ExpressionSyntax>([previous, right], () => ({ kind: 'ArithmeticExpressionSyntax', left: previous, operator: sign, right, location }));
            if (combined === null) return null;
            expression = combined;
            operator = tokens[position];
        }
        return expression;
    };
    const group = (): ConditionSyntax | null => {
        if (tokens[position] === '(') {
            if (!budget.enter()) return null;
            position++;
            try {
                const condition = or();
                if (budget.exceeded) return null;
                if (tokens[position] === ')') position++;
                else if ((strict || context.sourceOptions.numericMode === 'exact') && !malformedOperand) context.error(DiagnosticCodes.UnclosedConditionGroup, "Expected ')' in condition", location);
                return condition;
            } finally { budget.leave(); }
        }
        const leftStart = position;
        const leftOperand = operand(DiagnosticCodes.ExpectedCondition, 'Expected a condition');
        if (leftOperand === null) return null;
        let { text: left, expression: leftExpression } = leftOperand;
        if (arithmetic && isSign(tokens[position])) {
            if (leftExpression !== null) return refuseOperand(DiagnosticCodes.ExpectedComparisonOperator, 'Numeric arithmetic on the left of a comparison cannot be combined with a clock operand.');
            leftExpression = arithmeticOperand(left, leftStart);
            if (leftExpression === null) return null;
            left = tokens.slice(leftStart, position).join(' ');
        }
        const arithmeticLeft = leftExpression?.kind === 'ArithmeticExpressionSyntax';
        const skippedBeforeOperator = arithmeticLeft && skippedTokenBefore?.(position) !== undefined;
        let operator = tokens[position++];
        if (operator === 'starts' && tokens[position] === 'with') { operator += ' with'; position++; }
        if (!arithmetic && !strict && isSign(operator)) {
            // A non-command condition must not turn into an unconditional branch when it uses arithmetic.
            return refuseOperand(DiagnosticCodes.ExpectedComparisonOperator, `Expected a comparison operator after '${left}'`);
        }
        if ((arithmetic || strict) && (!Object.hasOwn(operators, operator) || skippedBeforeOperator)) {
            const message = arithmetic
                ? `Expected a comparison operator (==, !=, <, <=, >, >=) after '${left}'; the left side may add or subtract numeric values.`
                : `Expected a comparison operator after '${left}'`;
            if (arithmetic) return refuseOperand(DiagnosticCodes.ExpectedComparisonOperator, message);
            context.error(DiagnosticCodes.ExpectedComparisonOperator, message, location);
            return null;
        }
        const singleRight = 'Expected a single numeric operand on the right of the comparison.';
        if (arithmeticLeft && skippedTokenBefore?.(position) !== undefined) return refuseOperand(DiagnosticCodes.ExpectedComparisonValue, singleRight);
        const rightOperand = operand(DiagnosticCodes.ExpectedComparisonValue, 'Expected a value to compare against');
        if (rightOperand === null) return null;
        if (arithmetic && isSign(tokens[position])) return refuseOperand(DiagnosticCodes.ExpectedComparisonOperator, 'Only the left side of a comparison may add or subtract numeric values; the right side must be a single operand.');
        if (arithmeticLeft && skippedTokenBefore?.(position) !== undefined) return refuseOperand(DiagnosticCodes.ExpectedComparisonValue, singleRight);
        const { text: right, expression: rightExpression } = rightOperand;
        return left === undefined || right === undefined || operators[operator] === undefined ? null : { kind: 'ComparisonConditionSyntax', left, ...(leftExpression === null ? {} : { leftExpression }), operator: operators[operator], right: rightExpression ?? parseMappingSource(right, location, context), location };
    };
    const and = (): ConditionSyntax | null => {
        let left = group();
        while (left !== null && tokens[position] === 'and') {
            position++;
            const right = group();
            if (right === null) return null;
            const previous: ConditionSyntax = left;
            left = budget.build<ConditionSyntax>([previous, right], () => ({ kind: 'LogicalConditionSyntax', left: previous, operator: 'And', right, location }));
        }
        return left;
    };
    const or = (): ConditionSyntax | null => {
        let left = and();
        while (left !== null && tokens[position] === 'or') {
            position++;
            const right = and();
            if (right === null) return null;
            const previous: ConditionSyntax = left;
            left = budget.build<ConditionSyntax>([previous, right], () => ({ kind: 'LogicalConditionSyntax', left: previous, operator: 'Or', right, location }));
        }
        return left;
    };
    const condition = or();
    if (!budget.exceeded && condition !== null && position < tokens.length) {
        const token = tokens[position];
        const guidance = requirementContext !== undefined && token === 'message' ? { guidance: indentedRequirementMessage } : {};
        budgetContext.report({ severity: 'error', code: DiagnosticCodes.UnexpectedTokenInCondition, message: `Unexpected '${token}' in condition`, location, arguments: {}, ...guidance });
    } else if (!budget.exceeded && condition === null && !malformedOperand && !strict && context.sourceOptions.numericMode === 'exact') {
        context.error(DiagnosticCodes.ExpectedCondition, 'Expected a condition', location);
    }
    return condition;
}

function tokenizeComparison(regex: RegExp, text: string, legacy: boolean): { tokens: string[]; skippedTokenBefore?: (index: number) => string | undefined } {
    if (!legacy) return { tokens: text.match(regex) ?? [] };

    // Keep the gaps in legacy tokenization available to clock offsets without changing ordinary comparisons.
    const matches = [...text.matchAll(regex)];
    const skippedTokenBefore = (index: number): string | undefined => {
        const previous = matches[index - 1];
        const previousEnd = previous === undefined ? 0 : previous.index + previous[0].length;
        return text.slice(previousEnd, matches[index]?.index ?? text.length).match(nonWhitespace)?.[0];
    };
    return { tokens: matches.map(match => match[0]), skippedTokenBefore };
}

function conditionPattern(context: ParserContext, strict: boolean): RegExp {
    const whitespace = strict ? dotNetWhitespace : '\\s';
    const numeric = context.sourceOptions.numericMode === 'exact' ? `-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?(?=$|${whitespace}|[()])|` : '';
    const words = context.sourceOptions.numericMode === 'exact' && !strict ? '[\\w.$-]+|[^\\s]' : '[\\w.$-]+';
    return new RegExp(nativePattern(`"${stringBodyPattern}"|==|!=|>=|<=|>|<|\\(|\\)|\\+|${numeric}${words}`).source, 'gu');
}
