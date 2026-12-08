// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import type { ConditionSyntax } from '../Syntax/Conditions';
import type { ReadModelSyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { ScreenDataSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { screenDirectives } from './OutletInventory';
import type { ParserContext } from './ParserContext';
import { requireToneStatusColumn, validateQueryTone } from './QueryToneValidator';

interface Scoped<T> { readonly node: T; readonly scope: readonly string[] }

export function validateTableSearches(application: ApplicationSyntax, context: ParserContext, tonesOnly = false): void {
    const { slices } = new AuthoringProductionResolver(application);
    const queries = slices.flatMap(({ slice, scope }) => slice.queries.map(node => ({ node, scope })));
    const matching = tonesOnly ? [] : queries.filter(({ node }) => node.filters.some(filter => filter.matching != null));
    const toned = queries.filter(({ node }) => node.tones !== undefined);
    if (tonesOnly && toned.length === 0) return;
    if (matching.length > 0 || toned.length > 0) {
        const models = slices.flatMap(({ slice, scope }) => slice.readModels.map(node => ({ node, scope })));
        const textTypes = new Set(['String', ...application.concepts.filter(concept => concept.type === 'String' && concept.values.length === 0).map(concept => concept.name)]);
        const primitiveOf = (name: string): string => application.concepts.find(concept => concept.name === name)?.type ?? name;
        for (const { node, scope } of toned) {
            const [model] = resolve(node.returnType.name, scope, models);
            validateQueryTone(node, model?.node, primitiveOf, context);
        }
        for (const { node, scope } of matching) {
            const [model] = resolve(node.returnType.name, scope, models);
            for (const filter of node.filters) {
                if (filter.matching == null) continue;
                if (!isText(filter.type, textTypes)) {
                    context.error(DiagnosticCodes.MatchingFilterNeedsText, `Matching filter '${filter.name}' requires a String or String concept`, filter.location);
                } else {
                    for (const invalid of invalidComparisons(filter.matching, filter.name, model?.node, textTypes)) {
                        context.error(DiagnosticCodes.MatchingFilterComparisonUnsupported, "Expected a matching condition comparing a read-model text property to the filter argument with 'contains' or 'starts with'", invalid.location);
                    }
                }
            }
        }
    }

    const screens: Scoped<ScreenSyntax>[] = slices.flatMap(({ slice, scope }) => slice.screens.map(node => ({ node, scope })));
    const collect = (level: FeatureSyntax | ModuleSyntax, scope: readonly string[]): void => {
        for (const node of level.screens ?? []) screens.push({ node, scope });
        for (const feature of level.features) collect(feature, [...scope, feature.name]);
    };
    for (const node of application.screens ?? []) screens.push({ node, scope: [] });
    for (const module of application.modules) collect(module, [module.name]);

    for (const { slice, scope } of slices) {
        for (const adoption of slice.usedScreens ?? []) {
            const candidates = resolve(adoption.screen, scope, screens);
            if (candidates.length !== 1) continue;
            const directives = [...screenDirectives(candidates[0].node.directives)];
            for (const provision of adoption.provisions) {
                const resolved = resolve(provision.query, scope, queries);
                const tone = resolved.length === 1 ? resolved[0].node.tones?.[0] : undefined;
                if (tone === undefined) continue;
                for (const directive of directives) {
                    if (directive.kind === 'ScreenTableSyntax' && directive.target === provision.need) {
                        requireToneStatusColumn(directive, tone.field, context,
                            property => provision.mappings.find(mapping => mapping.field === property)?.path ?? property);
                    }
                }
            }
        }
    }

    for (const { node: screen, scope } of screens) {
        const directives = [...screenDirectives([...screen.directives, ...(screen.contributions ?? []).flatMap(contribution => contribution.directives)])];
        for (const table of directives) {
            if (table.kind !== 'ScreenTableSyntax') continue;
            const sources = directives.filter((data): data is ScreenDataSyntax => data.kind === 'ScreenDataSyntax' && data.type.name === table.target);
            const statuses = new Set(sources.flatMap(source => {
                const resolved = resolve(source.query, scope, queries);
                return resolved.length === 1 ? resolved[0].node.tones?.map(tone => tone.field) ?? [] : [];
            }));
            for (const status of statuses) requireToneStatusColumn(table, status, context);
            if (tonesOnly || table.search == null) continue;
            const { query, parameter, location } = table.search;
            const candidates = resolve(query, scope, queries);
            if (candidates.length !== 1) {
                if (candidates.length === 0) context.warning(DiagnosticCodes.UnknownQuery, `Unknown query '${query}' - nothing in scope declares it`, location);
                else context.warning(DiagnosticCodes.AmbiguousReference, `Ambiguous query '${query}' - it matches ${candidates.length} declarations equally well (${candidates.map(candidate => candidate.scope.join('.')).join(', ')}); qualify it to say which`, location);
                continue;
            }
            if (!candidates[0].node.filters.some(filter => filter.name === parameter && filter.matching != null)) {
                context.error(DiagnosticCodes.TableSearchFilterUnknown, `Search sets '${query}.${parameter}', but query '${query}' has no matching filter '${parameter}'`, location);
            }
            if (sources.length > 0 && !sources.some(source => {
                const sourceQueries = resolve(source.query, scope, queries);
                return sourceQueries.length === 1 && sourceQueries[0] === candidates[0];
            })) {
                context.warning(DiagnosticCodes.TableSearchQueryMismatch, `Search sets a filter of query '${query}', which does not supply the rows of table '${table.target}'`, location);
            }
        }
    }
}

const isText = (type: TypeRefSyntax, textTypes: ReadonlySet<string>): boolean => !type.isCollection && textTypes.has(type.name);

function* invalidComparisons(condition: ConditionSyntax, name: string, model: ReadModelSyntax | undefined, textTypes: ReadonlySet<string>): Generator<ConditionSyntax> {
    if (condition.kind === 'LogicalConditionSyntax') {
        yield* invalidComparisons(condition.left, name, model, textTypes);
        yield* invalidComparisons(condition.right, name, model, textTypes);
        return;
    }
    const property = model?.properties.find(candidate => candidate.name === condition.left);
    if (condition.leftExpression != null || (condition.operator !== 'Contains' && condition.operator !== 'StartsWith') ||
        condition.right.kind !== 'PathExpressionSyntax' || condition.right.path !== name || (model !== undefined && (property === undefined || !isText(property.type, textTypes)))) yield condition;
}

function resolve<T extends { readonly name: string }>(reference: string, scope: readonly string[], declarations: readonly Scoped<T>[]): Scoped<T>[] {
    const segments = reference.split('.');
    const name = segments.pop();
    const named = declarations.filter(candidate => candidate.node.name === name);
    if (segments.length > 0) return named.filter(candidate => candidate.scope.slice(-segments.length).join('.') === segments.join('.'));
    for (let depth = scope.length; depth >= 0; depth--) {
        const candidates = named.filter(candidate => depth <= candidate.scope.length && scope.slice(0, depth).every((part, index) => candidate.scope[index] === part));
        if (candidates.length > 0) return candidates;
    }
    return [];
}
