// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import type { EventSyntax, PropertySyntax } from '../Syntax/Declarations';
import type { ExpressionSyntax, PropertyMappingSyntax } from '../Syntax/Expressions';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';

export function validateClockMappings(application: ApplicationSyntax, context: ParserContext): void {
    const primitive = (type: string) => application.concepts.find(concept => concept.name === type)?.type ?? type;
    const resolver = new AuthoringProductionResolver(application);
    for (const { slice } of resolver.slices) {
        for (const command of slice.commands) {
            for (const production of command.produces) {
                const target = production.inlineEvent ?? resolver.resolve(production.event, slice).declaration?.node;
                if (target?.kind !== 'EventSyntax') continue;
                for (const mapping of production.mappings) {
                    const operand = clockOperand(mapping.source, command.properties);
                    validateMapping({ mapping, operand, target, primitive }, context);
                }
            }
        }
    }
}

interface ClockTarget {
    mapping: PropertyMappingSyntax;
    operand: string | undefined;
    target: EventSyntax;
    primitive: (type: string) => string;
}

function validateMapping({ mapping, operand, target, primitive }: ClockTarget, context: ParserContext): void {
    const source = mapping.source.kind === 'DateOfExpressionSyntax' ? mapping.source.operand : mapping.source;
    if (source.kind === 'ClockOffsetExpressionSyntax' && source.amountPath !== undefined) {
        context.error(DiagnosticCodes.UnsupportedSemanticSyntax, 'Clock value offsets are not admitted in event mappings.', mapping.source.location);
        return;
    }
    if (operand === undefined) {
        if (mapping.source.kind === 'DateOfExpressionSyntax') {
            context.error(DiagnosticCodes.UnsupportedSemanticSyntax,
                "A clock mapping accepts 'today', 'now', an offset of them, or 'date of' a 'now' operand.", mapping.source.location);
        }
        return;
    }

    const expected = operand === 'now' ? 'DateTime' : 'Date';
    const type = target.properties.find(property => property.name === mapping.property)?.type;
    if (type !== undefined && (type.isCollection || primitive(type.name) !== expected)) {
        context.error(DiagnosticCodes.ClockMappingTypeMismatch,
            `Clock source '${operand}' requires a scalar '${expected}' target for mapping '${mapping.property}'`, mapping.location,
            { ...diagnosticText('property', mapping.property), ...diagnosticText('clock', operand), ...diagnosticText('expected', expected) });
    }
}

function clockOperand(source: ExpressionSyntax, properties: readonly PropertySyntax[]): string | undefined {
    if (source.kind !== 'DateOfExpressionSyntax') return directClock(source, properties);
    return directClock(source.operand, properties) === 'now' ? 'date of now' : undefined;
}

function directClock(source: ExpressionSyntax, properties: readonly PropertySyntax[]): string | undefined {
    if (source.kind === 'ClockOffsetExpressionSyntax') {
        return source.clock === 'today' && !['day', 'days'].includes(source.unit) ? undefined : source.clock;
    }
    if (source.kind !== 'PathExpressionSyntax' || !['today', 'now'].includes(source.path)) return undefined;
    return properties.some(property => property.name === source.path) ? undefined : source.path;
}
