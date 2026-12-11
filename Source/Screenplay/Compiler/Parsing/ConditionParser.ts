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
import { ParserContext } from './ParserContext';
import { ConditionDepthBudget } from './ConditionDepthBudget';

const operators: Record<string, ComparisonOperator> = { '==': 'Equal', '!=': 'NotEqual', '>': 'GreaterThan', '>=': 'GreaterThanOrEqual', '<': 'LessThan', '<=': 'LessThanOrEqual', contains: 'Contains', 'starts with': 'StartsWith' };
const nonWhitespace = new RegExp(`[^${dotNetWhitespace.slice(1, -1)}]`, 'u');

// The existing C# condition grammar: comparisons, left-associative and/or, and grouped conditions.
// Previously omitted Legacy operands gain structure, not new parser diagnostics.
export function parseCondition(context: ParserContext, text: string, location: SourceLocation, options: boolean | { requirementContext: ParserContext } = false): ConditionSyntax | null {
    const strict = options === true;
    const requirement = typeof options !== 'boolean';
    const budgetContext = requirement ? options.requirementContext : context;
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
    const { tokens, skippedTokenBefore } = tokenizeComparison(regex, text, !strict && context.sourceOptions.numericMode !== 'exact');
    let position = 0;
    let malformedClock = false;
    const operand = (missingCode: string, missingMessage: string): { text: string; expression: ExpressionSyntax | null } | null => {
        const clock = parseClockOperand(clockContext, tokens, position, location, skippedTokenBefore);
        if (clock !== null) {
            position = clock.position;
            if (clock.expression === null) {
                malformedClock = true;
                return null;
            }
            return clock;
        }
        const text = tokens[position++];
        if (strict && text === undefined) {
            context.error(missingCode, missingMessage, location);
            return null;
        }
        return { text, expression: null };
    };
    const group = (): ConditionSyntax | null => {
        if (tokens[position] === '(') {
            if (!budget.enter()) return null;
            position++;
            try {
                const condition = or();
                if (budget.exceeded) return null;
                if (tokens[position] === ')') position++;
                else if (strict || context.sourceOptions.numericMode === 'exact') context.error(DiagnosticCodes.UnclosedConditionGroup, "Expected ')' in condition", location);
                return condition;
            } finally { budget.leave(); }
        }
        const leftOperand = operand(DiagnosticCodes.ExpectedCondition, 'Expected a condition');
        if (leftOperand === null) return null;
        const { text: left, expression: leftExpression } = leftOperand;
        let operator = tokens[position++];
        if (operator === 'starts' && tokens[position] === 'with') { operator += ' with'; position++; }
        if (strict && !Object.hasOwn(operators, operator)) {
            context.error(DiagnosticCodes.ExpectedComparisonOperator, `Expected a comparison operator after '${left}'`, location);
            return null;
        }
        const rightOperand = operand(DiagnosticCodes.ExpectedComparisonValue, 'Expected a value to compare against');
        if (rightOperand === null) return null;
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
        const guidance = requirement && token === 'message' ? { guidance: indentedRequirementMessage } : {};
        budgetContext.report({ severity: 'error', code: DiagnosticCodes.UnexpectedTokenInCondition, message: `Unexpected '${token}' in condition`, location, arguments: {}, ...guidance });
    } else if (!budget.exceeded && condition === null && !malformedClock && !strict && context.sourceOptions.numericMode === 'exact') {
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
        return text.slice(previous.index + previous[0].length, matches[index]?.index ?? text.length).match(nonWhitespace)?.[0];
    };
    return { tokens: matches.map(match => match[0]), skippedTokenBefore };
}

function conditionPattern(context: ParserContext, strict: boolean): RegExp {
    const whitespace = strict ? dotNetWhitespace : '\\s';
    const numeric = context.sourceOptions.numericMode === 'exact' ? `-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?(?=$|${whitespace}|[()])|` : '';
    const words = context.sourceOptions.numericMode === 'exact' && !strict ? '[\\w.$-]+|[^\\s]' : '[\\w.$-]+';
    return new RegExp(nativePattern(`"${stringBodyPattern}"|==|!=|>=|<=|>|<|\\(|\\)|\\+|${numeric}${words}`).source, 'gu');
}
