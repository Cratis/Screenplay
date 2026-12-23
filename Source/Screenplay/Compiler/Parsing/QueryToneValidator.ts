// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ConditionSyntax, ComparisonConditionSyntax } from '../Syntax/Conditions';
import type { PropertySyntax, ReadModelSyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { ExpressionSyntax } from '../Syntax/Expressions';
import type { QueryToneSyntax } from '../Syntax/QueryTones';
import type { QuerySyntax } from '../Syntax/Queries';
import type { ScreenDataSyntax, ScreenTableSyntax } from '../Syntax/Screens';
import type { ParserContext } from './ParserContext';
import type { SliceSyntax } from '../Syntax/Structure';
import { viewProperties } from './GuardedActionInputs';
import { rejectComputedFieldComparison } from './QueryComputedFieldValidator';
import { isPerformedQuery } from './QueryParser';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { isTimeOfDay } from './TimeOfDay';

export function queryResultProperties(subject: ScreenDataSyntax, slice: SliceSyntax, declarations: RefusalDeclarations): readonly PropertySyntax[] | null {
    const row = viewProperties(subject.type.name, slice, declarations);
    if (row === null) return null;
    const query = declarations.resolve(subject.query, slice, owner => owner.queries)?.node;
    const tone = query?.returnType.name === subject.type.name ? query.tones?.[0] : undefined;
    if (tone === undefined) return row;
    return [...row, ...queryToneFields(tone)];
}

export function queryToneFields(tone: QueryToneSyntax): PropertySyntax[] {
    const type: TypeRefSyntax = { kind: 'TypeRefSyntax', name: 'String', isCollection: false, isOptional: tone.otherwise === null, location: tone.location };
    return [tone.field, `${tone.field}Tone`].map(name => ({ kind: 'PropertySyntax', name, type, isIdentifier: false, location: tone.location }));
}

export function validateQueryTone(query: QuerySyntax, model: ReadModelSyntax | undefined, primitiveOf: (type: string) => string | undefined, context: ParserContext): void {
    const tone = query.tones?.[0];
    if (tone === undefined) return;
    if (isPerformedQuery(query)) {
        context.error(DiagnosticCodes.InvalidQueryTone, 'A query tone needs a declarative read-model query', tone.location);
        return;
    }
    if (model === undefined) return;
    if ([tone.field, `${tone.field}Tone`].some(field => model.properties.some(property => property.name === field))) {
        context.error(DiagnosticCodes.InvalidQueryTone, `Tone '${tone.field}' and its companion '${tone.field}Tone' cannot replace read model fields`, tone.location);
    }
    for (const comparison of tone.cases.flatMap(toneCase => [...comparisons(toneCase.condition)])) {
        if (rejectComputedFieldComparison(context, query, comparison, 'tone')) continue;
        const type = model.properties.find(property => property.name === comparison.left)?.type;
        const diagnostic = invalidComparison(comparison, type, type === undefined ? undefined : primitiveOf(type.name));
        if (diagnostic !== undefined) context.error(diagnostic[0], diagnostic[1], comparison.location);
    }
}

export function requireToneStatusColumn(table: ScreenTableSyntax, status: string, context: ParserContext, path: (property: string) => string = property => property): void {
    if (!table.columns.some(column => path(column.property) === status)) {
        context.warning(DiagnosticCodes.TonedTableWithoutStatusColumn, `Table '${table.target}' must show 'column ${status}' so its row tint is not the only cue`, table.location);
    }
}

export function* comparisons(condition: ConditionSyntax | null): Generator<ComparisonConditionSyntax> {
    if (condition === null) return;
    if (condition.kind === 'ComparisonConditionSyntax') yield condition;
    else {
        yield* comparisons(condition.left);
        yield* comparisons(condition.right);
    }
}

function isToday(expression: ExpressionSyntax): boolean {
    return (expression.kind === 'PathExpressionSyntax' && expression.path === 'today') ||
        (expression.kind === 'ClockOffsetExpressionSyntax' && expression.amountPath === undefined && expression.clock === 'today' && ['day', 'days'].includes(expression.unit));
}

function invalidComparison(comparison: ComparisonConditionSyntax, type: TypeRefSyntax | undefined, primitive: string | undefined): [string, string] | undefined {
    const { left, right, operator } = comparison;
    const today = isToday(right);
    if (usesRefusedClock(comparison, today, type, primitive)) {
        return [DiagnosticCodes.UnsupportedSemanticSyntax, "Query tone cases admit only a Date field compared with 'today' or 'today' offset in days; other clock forms are not admitted (#1229)"];
    }
    if (type === undefined || type.isCollection) {
        return [DiagnosticCodes.InvalidQueryTone, `Query tone condition requires a scalar row field, not '${left}'`];
    }
    if (!supportsComparison(comparison, today)) {
        return [DiagnosticCodes.InvalidQueryTone, "Query tone condition expects a row field compared with a literal or 'today' using ==, !=, <, <=, > or >="];
    }
    if (today && primitive !== 'Date') {
        return [DiagnosticCodes.InvalidQueryTone, `Query tone comparison with 'today' requires a Date field, not '${left}'`];
    }
    if (primitive === 'Time' && right.kind === 'LiteralExpressionSyntax' && right.value !== null && !(typeof right.value === 'string' && isTimeOfDay(right.value))) {
        return [DiagnosticCodes.InvalidQueryTone, "A query tone compares a Time field with a time of day, 'HH:mm' to 'HH:mm:ss.fffffff'"];
    }
    if (right.kind === 'LiteralExpressionSyntax' && right.value === null && operator !== 'Equal') {
        return [DiagnosticCodes.InvalidQueryTone, "A query tone can only test null with '=='"];
    }
    return undefined;
}

function usesRefusedClock(comparison: ComparisonConditionSyntax, today: boolean, type: TypeRefSyntax | undefined, primitive: string | undefined): boolean {
    if (comparison.leftExpression != null) return true;
    if (type === undefined && ['today', 'now'].includes(comparison.left)) return true;
    switch (comparison.right.kind) {
        case 'DateOfExpressionSyntax': return true;
        case 'PathExpressionSyntax': return comparison.right.path === 'now' || (today && primitive === 'DateTime');
        case 'ClockOffsetExpressionSyntax': return !today || primitive === 'DateTime';
        default: return false;
    }
}

function supportsComparison(comparison: ComparisonConditionSyntax, today: boolean): boolean {
    return (today || comparison.right.kind === 'LiteralExpressionSyntax') && !['Contains', 'StartsWith'].includes(comparison.operator);
}
