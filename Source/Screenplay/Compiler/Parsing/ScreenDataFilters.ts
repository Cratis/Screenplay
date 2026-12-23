// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ConceptSyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { ExpressionSyntax } from '../Syntax/Expressions';
import type { ScreenDataSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { screenDirectives } from './OutletInventory';
import type { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';
import { claimsTime } from './PrimitiveNames';
import { isTimeOfDay } from './TimeOfDay';

export function validateScreenDataFilters(application: ApplicationSyntax, context: ParserContext): void {
    const declarations = new RefusalDeclarations(application);
    const resolveQuery = (name: string, scope: readonly string[]) => declarations.resolveInScope(name, scope, slice => slice.queries)?.node;
    const validate = (screen: ScreenSyntax, scope: readonly string[]): void => {
        const directives = [...screenDirectives([...screen.directives, ...(screen.contributions ?? []).flatMap(contribution => contribution.directives)])];
        const sources = directives.filter((directive): directive is ScreenDataSyntax => directive.kind === 'ScreenDataSyntax' && !!directive.filters?.length);
        for (const source of sources) {
            const query = resolveQuery(source.query, scope);
            if (query === undefined) continue;
            const searches = new Set(directives.flatMap(directive => directive.kind === 'ScreenTableSyntax' && directive.search != null &&
                resolveQuery(directive.search.query, scope) === query ? [directive.search.parameter] : []));
            const assigned = new Set<string>();
            for (const { argument, value, location } of source.filters ?? []) {
                const parameter = query.filters.find(filter => filter.name === argument);
                const isKey = query.by?.name === argument || query.byParts?.some(key => key.name === argument);
                if (isKey || parameter === undefined || parameter.source != null) {
                    const reason = isKey ? `; '${argument}' is its by key` : parameter?.source == null ? '' : `; '${argument}' is supplied by its from clause`;
                    context.error(DiagnosticCodes.ScreenDataFilterUnknown, `Query '${query.name}' has no caller-supplied filter '${argument}'${reason}`, location);
                } else if (claimedTime(parameter.type, declarations) || !fits(value, parameter.type, declarations.concepts.get(parameter.type.name))) {
                    context.error(DiagnosticCodes.ScreenDataFilterValueMismatch, `Filter '${argument}' of query '${query.name}' needs a ${parameter.type.name} literal`, location);
                } else if (assigned.has(argument) || searches.has(argument)) {
                    context.error(DiagnosticCodes.ScreenDataFilterRepeated, `Filter '${argument}' of query '${query.name}' is set more than once on screen '${screen.name}'`, location);
                } else assigned.add(argument);
            }
        }
    };
    const walk = (level: ModuleSyntax | FeatureSyntax, scope: readonly string[]): void => {
        for (const screen of level.screens ?? []) validate(screen, scope);
        for (const feature of level.features) walk(feature, [...scope, feature.name]);
    };
    for (const screen of application.screens ?? []) validate(screen, []);
    for (const module of application.modules) walk(module, [module.name]);
    for (const { slice, scope } of declarations.slices) {
        for (const screen of slice.screens) validate(screen, scope);
    }
}

// A composite type or import named 'Time' is not the primitive, so no literal fits it.
function claimedTime(type: TypeRefSyntax, declarations: RefusalDeclarations): boolean {
    return type.name === 'Time' && !declarations.concepts.has(type.name) && claimsTime(declarations.application);
}

function fits(expression: ExpressionSyntax, type: TypeRefSyntax, concept: ConceptSyntax | undefined): boolean {
    if (type.isCollection || expression.kind !== 'LiteralExpressionSyntax' || expression.value === null) return false;
    const { value } = expression;
    switch (concept?.type ?? type.name) {
        case 'Enum': return typeof value === 'string' && concept!.values.includes(value);
        case 'String': return typeof value === 'string';
        case 'Bool': return typeof value === 'boolean';
        case 'Uuid': return typeof value === 'string' && /^[\da-f]{8}-[\da-f]{4}-[\da-f]{4}-[\da-f]{4}-[\da-f]{12}$/.test(value);
        case 'Date': return typeof value === 'string' && validDate(value);
        case 'DateTime': return typeof value === 'string' && validDate(value.slice(0, 10)) &&
            /^\d{4}-\d{2}-\d{2}T(?:[01]\d|2[0-3]):[0-5]\d:[0-5]\d\.\d{7}(?:Z|[+-](?:(?:0\d|1[0-3]):[0-5]\d|14:00))$/.test(value) &&
            Date.parse(value) >= -62135596800000 && Date.parse(value) <= 253402300799999;
        case 'Time': return typeof value === 'string' && isTimeOfDay(value);
        case 'Int': return typeof value === 'number' ? withinDecimal(value) && Number.isInteger(value) : typeof value === 'object' && !value.value.includes('.');
        case 'Decimal': return typeof value === 'number' ? withinDecimal(value) : typeof value === 'object';
        default: return false;
    }
}

// Convert Decimal.MaxValue explicitly to the same binary64 representation as legacy numbers.
const decimalLimit = Number('79228162514264337593543950335');
const withinDecimal = (value: number): boolean => Number.isFinite(value) && Math.abs(value) < decimalLimit;

function validDate(value: string): boolean {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000')) return false;
    const time = Date.parse(value);
    return Number.isFinite(time) && new Date(time).toISOString().slice(0, 10) === value;
}
