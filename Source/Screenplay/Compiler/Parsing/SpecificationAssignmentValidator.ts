// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import { ExpressionSyntax, PropertyMappingSyntax } from '../Syntax/Expressions';
import { canonicalExactText } from '../Syntax/ExactMathFacts';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { RefusalDeclarations } from './RefusalDeclarations';
import { redeliveryValue } from './RedeliveryValues';

export class SpecificationAssignmentValidator {
    constructor(private readonly declarations: RefusalDeclarations, private readonly shapes: ProjectionShapes, private readonly context: ParserContext) { }

    validate(assignments: readonly PropertyMappingSyntax[], properties: readonly PropertySyntax[] | null): void {
        for (const { property, source } of assignments) {
            const { value } = this.shapes.property(properties, property);
            if (value !== null) this.validateValue(source, value.type, property);
        }
    }

    private validateValue(expression: ExpressionSyntax, type: TypeRefSyntax, path: string): void {
        if (type.isOptional && expression.kind === 'LiteralExpressionSyntax' && expression.value === null) return;
        const properties = this.shapes.types.get(type.name)?.properties ?? null;
        const enumeration = this.declarations.concepts.get(type.name);
        const isEnum = !type.isCollection && enumeration?.type === 'Enum';
        const isKnownScalar = this.declarations.isScalar(type.name);
        if (expression.kind === 'ListExpressionSyntax') {
            this.validateList(expression, type, path, properties !== null || isKnownScalar);
            return;
        }
        if (expression.kind === 'ObjectExpressionSyntax') {
            if (type.isCollection) this.shapeError(expression, path, 'a list');
            else if (properties !== null) this.validateMembers(expression, properties, type.name, path);
            else if (isKnownScalar) this.shapeError(expression, path, 'a scalar');
            return;
        }
        if (expression.kind === 'LiteralExpressionSyntax' && (type.isCollection || properties !== null)) {
            this.shapeError(expression, path, type.isCollection ? 'a list' : 'an object');
            return;
        }
        if (!isEnum) return;
        const value = redeliveryValue(expression, type, this.declarations);
        if (value !== undefined && !(typeof value === 'string' && enumeration.values.includes(value))) {
            this.context.error(DiagnosticCodes.UnknownSpecificationEnumMember, `Value '${enumValueText(value)}' for '${path}' is not a declared member of enum '${enumeration.name}'`, expression.location);
        }
    }

    private validateList(expression: Extract<ExpressionSyntax, { kind: 'ListExpressionSyntax' }>, type: TypeRefSyntax, path: string, knownType: boolean): void {
        if (!type.isCollection) {
            if (knownType) this.shapeError(expression, path, 'a scalar or object');
            return;
        }
        const element = { ...type, isCollection: false, isOptional: false };
        for (const item of expression.items) this.validateValue(item, element, path);
    }

    private validateMembers(expression: Extract<ExpressionSyntax, { kind: 'ObjectExpressionSyntax' }>, properties: readonly PropertySyntax[], type: string, path: string): void {
        for (const member of expression.members) {
            const { value, missing } = this.shapes.property(properties, member.name);
            if (value !== null) this.validateValue(member.value, value.type, `${path}.${member.name}`);
            else if (missing) this.context.error(DiagnosticCodes.UnknownStructuredValueMember, `Unknown property '${member.name}' in structured value for '${type}'`, member.location);
        }
    }

    private shapeError(expression: ExpressionSyntax, path: string, expected: string): void {
        this.context.error(DiagnosticCodes.IncompatibleStructuredValue, `Value for '${path}' must be ${expected}`, expression.location);
    }
}

function enumValueText(value: ReturnType<typeof redeliveryValue>): string {
    if (typeof value === 'object' && value !== null && 'literalType' in value) return canonicalExactText(value);
    if (typeof value === 'boolean') return value ? 'True' : 'False';
    // .NET General formats legacy doubles in scientific notation outside this range.
    if (typeof value === 'number' && Number.isFinite(value)) {
        if (Object.is(value, -0)) return '-0';
        const magnitude = Math.abs(value);
        if (magnitude !== 0 && (magnitude < 0.0001 || magnitude >= 1e17)) {
            return value.toExponential().replace(/e([+-])(\d+)$/, (_, sign: string, exponent: string) => `E${sign}${exponent.padStart(2, '0')}`);
        }
    }
    return String(value);
}
