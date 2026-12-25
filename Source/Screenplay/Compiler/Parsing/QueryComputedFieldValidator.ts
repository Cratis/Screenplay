// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { ComparisonConditionSyntax } from '../Syntax/Conditions';
import type { PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { ExpressionSyntax } from '../Syntax/Expressions';
import type { QueryComputedFieldSyntax, QuerySyntax } from '../Syntax/Queries';
import type { ParserContext } from './ParserContext';
import { computedQueryShape } from './QueryComputedFieldParser';
import { isPerformedQuery } from './QueryParser';

const invalid = DiagnosticCodes.InvalidQueryComputedField;

export function validateQueryComputedFields(query: QuerySyntax, row: readonly PropertySyntax[] | undefined, primitiveOf: (type: string) => string | undefined, context: ParserContext): void {
    const names = new Set((query.tones ?? []).flatMap(tone => [tone.field, `${tone.field}Tone`]));
    const keyed = query.by !== null || (query.byParts?.length ?? 0) > 0;
    const supported = !isPerformedQuery(query) && (query.returnType.isCollection || (keyed && query.returnType.isOptional));
    for (const field of query.computedFields ?? []) {
        if (!supported) {
            context.error(invalid, computedQueryShape, field.location);
            continue;
        }
        if (names.has(field.field) || row?.some(property => property.name === field.field) === true) {
            context.error(invalid, `Computed query field '${field.field}' conflicts with a read model field, tone or another computed field`, field.location);
        }
        names.add(field.field);
        if (field.from === 'today' && field.to === 'today') {
            context.error(invalid, "A computed query field needs at least one Date field; both operands cannot be 'today'", field.location);
        }
        for (const operand of new Set([field.from, field.to])) {
            if (operand === 'today' || rejectComputedFieldPath(context, query, operand, 'compute', field.location) || row === undefined) continue;
            const type = row.find(property => property.name === operand)?.type;
            const primitive = type === undefined ? undefined : primitiveOf(type.name);
            if (primitive === 'DateTime') {
                context.error(invalid, `Computed query field '${field.field}' cannot use DateTime operand '${operand}'; use Date fields`, field.location);
            } else if (primitive !== 'Date' || type?.isCollection !== false) {
                context.error(invalid, `Computed query field '${field.field}' needs a scalar Date field or 'today', not '${operand}'`, field.location);
            }
        }
    }
}

export function computedResultProperty(field: QueryComputedFieldSyntax, row: readonly PropertySyntax[]): PropertySyntax {
    const isOptional = row.some(property => property.type.isOptional && [field.from, field.to].some(operand => operand !== 'today' && operand === property.name));
    const type: TypeRefSyntax = { kind: 'TypeRefSyntax', name: 'Int', isCollection: false, isOptional, location: field.location };
    return { kind: 'PropertySyntax', name: field.field, type, isIdentifier: false, location: field.location };
}

export function rejectComputedFieldPath(context: ParserContext, query: QuerySyntax, path: string, directive: string, location: SourceLocation): boolean {
    const field = path.split('.')[0];
    if (query.computedFields?.some(candidate => candidate.field === field) !== true) return false;
    context.error(invalid, `Computed query field '${field}' cannot be used in '${directive}'`, location);
    return true;
}

export function rejectComputedFieldComparison(context: ParserContext, query: QuerySyntax, comparison: ComparisonConditionSyntax, directive: string, matching = false): boolean {
    if (!query.computedFields?.length) return false;
    const paths = comparison.leftExpression == null ? [comparison.left] : operandPaths(comparison.leftExpression);
    if (!matching) paths.push(...operandPaths(comparison.right).filter(path => path !== 'today' && path !== 'now'));
    return paths.some(path => rejectComputedFieldPath(context, query, path, directive, comparison.location));
}

function operandPaths(expression: ExpressionSyntax): string[] {
    switch (expression.kind) {
        case 'PathExpressionSyntax': return [expression.path];
        case 'ArithmeticExpressionSyntax': return [...operandPaths(expression.left), ...operandPaths(expression.right)];
        case 'DateOfExpressionSyntax': return operandPaths(expression.operand);
        case 'ClockOffsetExpressionSyntax': return expression.amountPath === undefined ? [] : [expression.amountPath];
        default: return [];
    }
}
