// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ComparisonConditionSyntax } from '../Syntax/Conditions';
import type { ReadModelSyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { QueryRowFilterSyntax, QuerySyntax } from '../Syntax/Queries';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import { parseCondition } from './ConditionParser';
import { ParserContext } from './ParserContext';
import { rejectComputedFieldComparison } from './QueryComputedFieldValidator';
import { isPerformedQuery } from './QueryParser';
import { comparisons } from './QueryToneValidator';
import { locationOf, type SourceLine } from './SourceLine';
import { isTimeOfDay } from './TimeOfDay';

const unsupportedOperands = "Query filters admit literals, 'today' with whole days and 'now' with whole days, hours or minutes; date of, value offsets and arithmetic are not admitted (#1229)";
const invalidFilter = DiagnosticCodes.InvalidQueryRowFilter;
// The .NET Decimal maximum rounds to this boundary when parsed through a double.
const decimalExclusiveLimit = 2 ** 96;

const predicateStart = nativePattern(`^(?:\\(|date${dotNetWhitespace}+of${dotNetWhitespace}|[\\w.$]+${dotNetWhitespace}*(?:[=!<>+-]|${dotNetWhitespace}+(?:contains|starts${dotNetWhitespace}+with)${dotNetWhitespace}+"))`);

export const isRowPredicate = (text: string): boolean => predicateStart.test(text);

export function parseQueryRowFilter(context: ParserContext, line: SourceLine, text: string): QueryRowFilterSyntax | undefined {
    const location = locationOf(line);
    const temporary = new ParserContext(context.reader, context.path, context.languages);
    temporary.sourceOptions = context.sourceOptions;
    temporary.deferIdentityValidation = true;
    const condition = parseCondition(temporary, text, location, { strict: true, arithmetic: true });
    // A caller detail is resolved after composition; keep the condition for identity validation.
    if (condition !== null && temporary.diagnostics.every(diagnostic => diagnostic.code === DiagnosticCodes.UnknownContextIdentityProperty)) return { kind: 'QueryRowFilterSyntax', condition, location };

    const arithmetic = temporary.diagnostics.some(diagnostic => diagnostic.message.startsWith('Only the left side of a comparison may add or subtract'));
    context.error(arithmetic ? DiagnosticCodes.UnsupportedSemanticSyntax : invalidFilter,
        arithmetic ? unsupportedOperands : "Expected 'filter <field> <op> <value>' with ==, !=, <, <=, > or >=", location);
    return undefined;
}

export function validateQueryRowFilters(query: QuerySyntax, rowFilters: readonly QueryRowFilterSyntax[], model: ReadModelSyntax | undefined, primitiveOf: (type: string) => string | undefined, context: ParserContext): void {
    if (!query.returnType.isCollection || query.by !== null || (query.byParts?.length ?? 0) > 0 || isPerformedQuery(query)) {
        context.error(invalidFilter, 'Fixed query filters require an unkeyed declarative read-model collection query', rowFilters[0].location);
        return;
    }

    if (model === undefined) return;
    for (const filter of rowFilters) {
        for (const comparison of comparisons(filter.condition)) {
            if (rejectComputedFieldComparison(context, query, comparison, 'filter')) continue;
            const type = model.properties.find(property => property.name === comparison.left)?.type;
            const diagnostic = checkComparison(comparison, type, type === undefined ? undefined : primitiveOf(type.name));
            if (diagnostic !== undefined) context.error(diagnostic[0], diagnostic[1], comparison.location);
        }
    }
}

function checkComparison(comparison: ComparisonConditionSyntax, type: TypeRefSyntax | undefined, primitive: string | undefined): [string, string] | undefined {
    const { left, right, operator } = comparison;
    const offset = right.kind === 'ClockOffsetExpressionSyntax' ? right : undefined;
    const clock = right.kind === 'PathExpressionSyntax' ? right.path : offset?.clock;
    if (comparison.leftExpression != null || right.kind === 'DateOfExpressionSyntax' || offset?.amountPath !== undefined ||
        (offset?.clock === 'today' && offset.unit !== 'day' && offset.unit !== 'days')) {
        return [DiagnosticCodes.UnsupportedSemanticSyntax, unsupportedOperands];
    }
    if (type === undefined || type.isCollection) return [invalidFilter, `Query filter condition requires a scalar row field, not '${left}'`];
    if ((clock !== 'today' && clock !== 'now' && right.kind !== 'LiteralExpressionSyntax') || operator === 'Contains' || operator === 'StartsWith') {
        return [invalidFilter, "Query filter condition expects a row field compared with a literal, 'today' or 'now' using ==, !=, <, <=, > or >="];
    }
    if (clock === 'today' && primitive === 'DateTime') {
        return [DiagnosticCodes.UnsupportedSemanticSyntax, "Query filters cannot compare a DateTime field with 'today'; use 'now - N days' instead (#1229)"];
    }
    if (clock === 'today' && primitive !== 'Date') return [invalidFilter, `Query filter comparison with 'today' requires a Date field, not '${left}'`];
    if (clock === 'now' && primitive !== 'DateTime') return [invalidFilter, `Query filter comparison with 'now' requires a DateTime field, not '${left}'`];
    if (primitive === 'Time' && right.kind === 'LiteralExpressionSyntax' && right.value !== null && !(typeof right.value === 'string' && isTimeOfDay(right.value))) {
        return [invalidFilter, "A query filter compares a Time field with a time of day, 'HH:mm' to 'HH:mm:ss.fffffff'"];
    }
    if (right.kind === 'LiteralExpressionSyntax' && typeof right.value === 'number' && (!Number.isFinite(right.value) || Math.abs(right.value) >= decimalExclusiveLimit)) {
        return [invalidFilter, 'Query filter numeric literal is outside the portable Decimal range'];
    }
    if (right.kind === 'LiteralExpressionSyntax' && right.value === null && operator !== 'Equal') return [invalidFilter, "A query filter can only test null with '=='"];
    return undefined;
}
