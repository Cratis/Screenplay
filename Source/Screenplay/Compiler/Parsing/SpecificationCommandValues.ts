// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CommandSyntax } from '../Syntax/Commands';
import { ComparisonConditionSyntax, ComparisonOperator, ConditionSyntax } from '../Syntax/Conditions';
import { EventSyntax, TypeRefSyntax } from '../Syntax/Declarations';
import { exactCompare, exactEqual } from '../Syntax/ExactMathFacts';
import { ExpressionSyntax } from '../Syntax/Expressions';
import { ProducesSyntax } from '../Syntax/Reactions';
import { SpecificationCommandSyntax, SpecificationEventSyntax } from '../Syntax/Specifications';
import { RedeliveryValue } from './RedeliveryValue';
import { redeliveryValue } from './RedeliveryValues';
import { RefusalDeclarations } from './RefusalDeclarations';

const isExact = (value: RedeliveryValue) => typeof value === 'object' && value !== null && 'literalType' in value;

function equals(left: RedeliveryValue, right: RedeliveryValue): boolean {
    if (isExact(left) || isExact(right)) return isExact(left) && isExact(right) && exactEqual(left, right);
    if (typeof left === 'object' && left !== null && 'canonical' in left) {
        return typeof right === 'object' && right !== null && 'canonical' in right && left.canonical === right.canonical;
    }
    return left === right;
}

function compare(operator: ComparisonOperator, left: RedeliveryValue, right: RedeliveryValue): boolean | undefined {
    if (operator === 'Equal') return equals(left, right);
    if (operator === 'NotEqual') return !equals(left, right);
    if (!isExact(left) || !isExact(right)) return undefined;
    const order = exactCompare(left, right);
    switch (operator) {
        case 'GreaterThan': return order > 0;
        case 'GreaterThanOrEqual': return order >= 0;
        case 'LessThan': return order < 0;
        case 'LessThanOrEqual': return order <= 0;
        default: return undefined;
    }
}

export class SpecificationCommandValues {
    constructor(readonly command: CommandSyntax, private readonly action: SpecificationCommandSyntax, private readonly declarations: RefusalDeclarations) { }

    contradicts(producer: ProducesSyntax, expected: SpecificationEventSyntax, event: EventSyntax): boolean {
        if (this.condition(producer.when) === false) return true;
        return expected.values.some(assignment => {
            const type = this.declarations.property(event.properties, assignment.property)?.type;
            const mappings = producer.mappings.filter(mapping => mapping.property === assignment.property);
            if (type === undefined || mappings.length !== 1) return false;
            const stated = redeliveryValue(assignment.source, type, this.declarations);
            const produced = this.producedValue(mappings[0].source, type);
            return stated !== undefined && produced !== undefined && !equals(stated, produced);
        });
    }

    condition(condition: ConditionSyntax | null | undefined): boolean | undefined {
        if (condition == null) return true;
        if (condition.kind === 'LogicalConditionSyntax') {
            const left = this.condition(condition.left);
            const right = this.condition(condition.right);
            if (condition.operator === 'And') {
                return left === false || right === false ? false : left === true && right === true ? true : undefined;
            }
            return left === true || right === true ? true : left === false && right === false ? false : undefined;
        }
        const property = this.declarations.property(this.command.properties, condition.left);
        if (property === null || condition.leftExpression != null) return undefined;
        const actual = this.testsAbsence(condition, property.type) ? null : this.commandValue(condition.left, property.type);
        const expected = this.producedValue(condition.right, property.type);
        return actual === undefined || expected === undefined ? undefined : compare(condition.operator, actual, expected);
    }

    // Leaving an optional property out is what a comparison with null tests; to every other comparison it stays unknown.
    // So does a nested path: its value is supplied inside the property that holds it.
    private testsAbsence(comparison: ComparisonConditionSyntax, type: TypeRefSyntax): boolean {
        return type.isOptional && !comparison.left.includes('.') &&
            comparison.right.kind === 'LiteralExpressionSyntax' && comparison.right.value === null &&
            !this.action.values.some(assignment => assignment.property === comparison.left);
    }

    private producedValue(expression: ExpressionSyntax, target: TypeRefSyntax): RedeliveryValue | undefined {
        if (expression.kind === 'PathExpressionSyntax') {
            const property = this.declarations.property(this.command.properties, expression.path);
            if (property !== null) return this.commandValue(expression.path, property.type);
            const enumeration = this.declarations.concepts.get(target.name);
            // State paths are not enum literals just because the target is an enum.
            if (target.isCollection || enumeration?.type !== 'Enum' || !enumeration.values.some(member => expression.path === member || expression.path === `${enumeration.name}.${member}`)) return undefined;
        }
        return redeliveryValue(expression, target, this.declarations);
    }

    private commandValue(path: string, type: TypeRefSyntax): RedeliveryValue | undefined {
        const matches = this.action.values.filter(assignment => assignment.property === path);
        return matches.length === 1 ? redeliveryValue(matches[0].source, type, this.declarations) : undefined;
    }
}
