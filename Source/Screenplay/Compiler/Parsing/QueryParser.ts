// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthorizeSyntax } from '../Syntax/Authorization';
import { AvailableSyntax } from '../Syntax/Availability';
import { CommandCalendarSyntax } from '../Syntax/Calendar';
import { parseCalendarDeclaration, queryCalendarKeyword } from './CalendarDeclarationParser';
import { addAvailabilityGate, isAvailabilityGate } from './AvailabilityParser';
import { NarrowSyntax, QueryComputedFieldSyntax, QueryParameterSyntax, QueryRowFilterSyntax, QuerySyntax } from '../Syntax/Queries';
import { isRowPredicate, parseQueryRowFilter } from './QueryRowFilters';
import type { QueryToneSyntax } from '../Syntax/QueryTones';
import { parseQueryComputedField } from './QueryComputedFieldParser';
import { parseQueryTone, rejectDuplicateQueryTone } from './QueryToneParser';
import { pattern } from '../Text/patterns';
import { combineAuthorize, parseAuthorize } from './AuthorizeParser';
import { parseDescription } from './DescriptionParser';
import { parseMappingSource } from './ExpressionParser';
import { firstWord, splitTopLevel } from './LineText';
import { parseCondition } from './ConditionParser';
import { ParserContext } from './ParserContext';
import { parseTypeRef, reportLegacyOptionalSuffix } from './PropertyLineParser';
import { locationOf, SourceLine } from './SourceLine';

const header = pattern('^query\\s+([A-Za-z_]\\w*)\\s*=>\\s*(observable\\s+)?([\\w.]+(?:\\[\\])?(?:\\?|\\s+optional)?)$');
const parameterPattern = pattern('^([a-z_]\\w*)\\s+([\\w.]+(?:\\[\\])?(?:\\?|\\s+optional)?)(?:\\s+from\\s+(.+))?$');
const scopePattern = pattern('^scoped\\s+to\\s+([a-z_]\\w*)$');

// Query directives this compiler does not model. They are skipped whole.
const opaqueDirectives = new Set(['performer']);

const performedQueries = new WeakSet<QuerySyntax>();

// Performer bodies remain opaque on the syntax wire, but agent admission must remember their presence.
export function isPerformedQuery(query: QuerySyntax): boolean { return performedQueries.has(query); }

export function parseQuery(context: ParserContext, line: SourceLine): QuerySyntax {
    const match = header.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidQueryDeclaration, `Invalid query declaration '${line.content}' - expected 'query <Name> => [observable] <ReadModel>'`, locationOf(line));
        context.skipBlock(line.indent);
        return {
            kind: 'QuerySyntax', name: firstWord(line.content), returnType: parseTypeRef('', locationOf(line)), by: null, filters: [],
            description: null, isObservable: false, scope: null, authorize: null, location: locationOf(line),
        };
    }
    const name = match[1];
    const returnType = parseTypeRef(match[3], { ...locationOf(line), column: line.indent + 1 + match[0].length - match[3].length });
    // This one '?' has no equivalent keyword spelling: 'observable optional' is a live query
    // returning the type named 'optional'. It is neither deprecated nor a migration occurrence.
    if (!(match[2] === undefined && returnType.name === 'observable' && returnType.isOptional && !returnType.isCollection)) {
        reportLegacyOptionalSuffix(context, returnType, line);
    }
    let by: QueryParameterSyntax | null = null;
    const byParts: QueryParameterSyntax[] = [];
    let hasBy = false;
    const filters: QueryParameterSyntax[] = [];
    const rowFilters: QueryRowFilterSyntax[] = [];
    let description: string | null = null;
    let scope: string | null = null;
    let narrow: NarrowSyntax | undefined;
    let tone: QueryToneSyntax | undefined;
    const computedFields: QueryComputedFieldSyntax[] = [];
    let sawTone = false;
    let calendar: CommandCalendarSyntax | null = null;
    let sawCalendar = false;
    let authorize: AuthorizeSyntax | null = null;
    const available: AvailableSyntax[] = [];
    let authorizationDepthExceeded = false;
    let performed = false;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const keyword = firstWord(child.content);
        if (keyword === 'description') {
            description = parseDescription(context, child, description, `Query '${name}'`);
        } else if (keyword === 'by') {
            if (child.content === 'by') {
                if (hasBy) context.error(DiagnosticCodes.InvalidReadModelKeyLookup, 'A query cannot combine a by block with another by declaration.', locationOf(child));
                by = null;
                byParts.length = 0;
                for (let part = context.peekChild(child.indent); part !== undefined; part = context.peekChild(child.indent)) {
                    context.reader.takeSignificant();
                    const parsed = parseParameter(context, part, '');
                    if (parsed !== undefined) byParts.push(parsed);
                }
                if (byParts.length < 2 || new Set(byParts.map(part => part.name)).size !== byParts.length) {
                    context.error(DiagnosticCodes.InvalidReadModelKeyLookup, 'A query by block requires at least two distinct named key parts.', locationOf(child));
                }
                hasBy = true;
            } else {
                const parameter = parseParameter(context, child, 'by');
                if (parameter !== undefined) {
                    if (hasBy) context.error(DiagnosticCodes.InvalidQueryParameter, `Query '${name}' already declares 'by' - a query can have at most one key parameter`, locationOf(child));
                    if (byParts.length > 0) context.error(DiagnosticCodes.InvalidReadModelKeyLookup, 'A query cannot combine a by block with a single by line.', locationOf(child));
                    byParts.length = 0;
                    by = parameter;
                    hasBy = true;
                }
            }
        } else if (queryCalendarKeyword.test(child.content)) {
            const declaration = parseCalendarDeclaration(child);
            const nested = context.peekChild(child.indent);
            if (sawCalendar || declaration === null) {
                context.error(DiagnosticCodes.InvalidQueryCalendar, `A query declares at most one 'calendar "<id>"' or 'calendar from $context.<member>'.`, locationOf(child));
            } else if (nested !== undefined) {
                context.error(DiagnosticCodes.InvalidQueryCalendar, 'A query calendar does not accept nested declarations.', locationOf(nested));
            } else {
                calendar = declaration;
            }
            sawCalendar = true;
            context.skipBlock(child.indent);
        } else if (keyword === 'compute') {
            const field = parseQueryComputedField(context, child);
            if (field !== undefined) computedFields.push(field);
        } else if (keyword === 'tone') {
            if (sawTone) rejectDuplicateQueryTone(context, child);
            else tone = parseQueryTone(context, child);
            sawTone = true;
        } else if (keyword === 'filter') {
            const text = child.content.slice('filter'.length).trimStart();
            if (isRowPredicate(text)) {
                const filter = parseQueryRowFilter(context, child, text);
                if (filter !== undefined) rowFilters.push(filter);
            } else {
                const filter = parseParameter(context, child, 'filter');
                if (filter !== undefined) filters.push(filter);
            }
        } else if (keyword === 'authorize') {
            const next = parseAuthorize(context, child);
            if (!authorizationDepthExceeded) {
                const previous = authorize;
                authorize = combineAuthorize(authorize, next, context);
                authorizationDepthExceeded = previous !== null && authorize === null;
            }
        } else if (keyword === 'available' && isAvailabilityGate(child.content)) {
            addAvailabilityGate(context, child, available);
        } else if (keyword === 'narrow') {
            const narrowing = /^narrow\s+([A-Z]\w*)$/.exec(child.content);
            if (narrowing === null) {
                context.error(DiagnosticCodes.UnknownQueryDirective, `Invalid narrow declaration '${child.content}' - expected 'narrow <Policy>'`, locationOf(child));
            } else if (narrow !== undefined) {
                context.error(DiagnosticCodes.UnknownQueryDirective, "A query declares at most one 'narrow' policy; combine the conditions in one policy.", locationOf(child));
            } else {
                narrow = { kind: 'NarrowSyntax', policy: narrowing[1], location: locationOf(child) };
            }
        } else if (keyword === 'scoped') {
            scope = parseScope(context, child, scope, name) ?? scope;
        } else if (opaqueDirectives.has(keyword)) {
            performed = true;
            context.skipOpaqueBlock(child.indent);
        } else {
            context.error(DiagnosticCodes.UnknownQueryDirective, `Unexpected '${child.content}' in query body - expected description, by, filter, calendar, authorize, available, narrow, scoped or performer`, locationOf(child));
            context.skipBlock(child.indent);
        }
    }
    const query: QuerySyntax = {
        kind: 'QuerySyntax',
        name,
        returnType,
        by,
        ...(byParts.length > 0 ? { byParts } : {}),
        filters,
        ...(rowFilters.length > 0 ? { rowFilters } : {}),
        ...(calendar === null ? {} : { calendar }),
        description,
        isObservable: match[2] !== undefined,
        scope,
        authorize,
        ...(available.length > 0 ? { available } : {}),
        ...(narrow === undefined ? {} : { narrow }),
        ...(tone === undefined ? {} : { tones: [tone] }),
        ...(computedFields.length === 0 ? {} : { computedFields }),
        location: locationOf(line),
    };
    if (performed) {
        performedQueries.add(query);
        validatePerformedQueryArguments(context, query);
    }
    return query;
}

function validatePerformedQueryArguments(context: ParserContext, query: QuerySyntax): void {
    const keys = query.by === null ? query.byParts ?? [] : [query.by];
    for (const parameter of [...keys, ...query.filters]) {
        // The legacy $context check remains in the native binder.
        if (parameter.source?.kind !== 'IdentityExpressionSyntax') continue;
        context.error(DiagnosticCodes.ContextSourcedPerformedQueryArgument,
            `Query '${query.name}' argument '${parameter.name}' is sourced from context, which is not supported for performer queries; use a caller-supplied argument instead.`,
            parameter.location, { ...diagnosticText('query', query.name), ...diagnosticText('argument', parameter.name) });
    }
}

export const parseQueryParameter = (context: ParserContext, line: SourceLine, keyword: string): QueryParameterSyntax | undefined => parseParameter(context, line, keyword);

function parseParameter(context: ParserContext, line: SourceLine, keyword: string): QueryParameterSyntax | undefined {
    const parameter = line.content.substring(keyword.length).trimStart();
    const matchingAt = matchingParameter(parameter);
    const match = parameterPattern.exec((matchingAt < 0 ? parameter : parameter.slice(0, matchingAt)).trim());
    if (match === null || (matchingAt >= 0 && keyword !== 'filter')) {
        const form = keyword === 'filter' ? 'filter <name> <Type> [from <source>] [matching <condition>] or filter <field> <op> <value>' : `${keyword} <name> <Type> [from <source>]`;
        context.error(DiagnosticCodes.InvalidQueryParameter, `Invalid '${keyword}' parameter '${line.content}' - expected '${form}'`, locationOf(line));
        return undefined;
    }
    const nameOffset = line.content.indexOf(match[1], keyword.length);
    const type = parseTypeRef(match[2], { ...locationOf(line), column: line.indent + 1 + line.content.indexOf(match[2], nameOffset + match[1].length) });
    reportLegacyOptionalSuffix(context, type, line);
    const matching = matchingAt < 0 ? null : parseMatching(context, parameter.slice(matchingAt + ' matching'.length).trim(), line);
    return { kind: 'QueryParameterSyntax', name: match[1], type, source: match[3] === undefined ? null : parseMappingSource(match[3], locationOf(line), context.valueContext),
        ...(matching === null ? {} : { matching }), location: locationOf(line) };
}

function matchingParameter(parameter: string): number {
    let offset = 0;
    for (const token of splitTopLevel(parameter, ' ')) {
        if (token === 'matching' && offset > 0 && parameterPattern.test(parameter.slice(0, offset - 1).trim())) return offset - 1;
        offset += token.length + 1;
    }
    return -1;
}

function parseMatching(context: ParserContext, text: string, line: SourceLine) {
    const temporary = new ParserContext(context.reader, context.path, context.languages);
    temporary.sourceOptions = context.sourceOptions;
    temporary.deferIdentityValidation = true;
    const condition = parseCondition(temporary, text, locationOf(line), true);
    if (condition !== null && temporary.diagnostics.length === 0) return condition;
    context.error(DiagnosticCodes.MatchingFilterComparisonUnsupported, 'Expected a matching condition comparing a read-model text property to the filter argument with \'contains\' or \'starts with\'', locationOf(line));
    return null;
}

function parseScope(context: ParserContext, line: SourceLine, existing: string | null, queryName: string): string | undefined {
    const match = scopePattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidScopeDeclaration, `Invalid scope declaration '${line.content}' - expected 'scoped to <scope>'`, locationOf(line));
        return undefined;
    }
    if (existing !== null) {
        context.error(DiagnosticCodes.DuplicateScope, `Query '${queryName}' already declares a scope - results are narrowed one way`, locationOf(line));
        return undefined;
    }
    return match[1];
}
