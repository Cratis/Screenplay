// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import type { ComparisonConditionSyntax, ConditionSyntax } from '../Syntax/Conditions';
import type { PropertySyntax, ReadModelSyntax, TypeRefSyntax } from '../Syntax/Declarations';
import type { ScreenDataSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { screenDirectives } from './OutletInventory';
import type { ParserContext } from './ParserContext';
import { isPerformedQuery } from './QueryParser';
import { rejectComputedFieldComparison, rejectComputedFieldPath, validateQueryComputedFields } from './QueryComputedFieldValidator';
import { validateQueryRowFilters } from './QueryRowFilters';
import { requireToneStatusColumn, validateQueryTone } from './QueryToneValidator';
import { claimsTime, primitiveTypeNamesIn } from './PrimitiveNames';

interface Scoped<T> { readonly node: T; readonly scope: readonly string[] }

export function validateTableSearches(application: ApplicationSyntax, context: ParserContext, mergedOnly = false): void {
    const { slices } = context.productions(application);
    const queries = slices.flatMap(({ slice, scope }) => slice.queries.map(node => ({ node, scope })));
    const filtered = queries.filter(({ node }) => node.filters.length > 0);
    const models = slices.flatMap(({ slice, scope }) => slice.readModels.map(node => ({ node, scope })));
    const propertiesOf = (name: string): readonly PropertySyntax[] | undefined => {
        const types = application.types.filter(type => type.name === name);
        return types.length === 1 ? types[0].properties : undefined;
    };
    const toned = queries.filter(({ node }) => node.tones !== undefined);
    const fixed = queries.flatMap(({ node, scope }) => node.rowFilters === undefined ? [] : [{ node, scope, rowFilters: node.rowFilters }]);
    const computed = queries.filter(({ node }) => node.computedFields !== undefined);
    if (filtered.length > 0 || toned.length > 0 || fixed.length > 0 || computed.length > 0) {
        const scalarTypes = new Set([...primitiveTypeNamesIn(application), ...application.concepts.map(concept => concept.name)]);
        const textTypes = new Set(['String', ...application.concepts.filter(concept => concept.type === 'String' && concept.values.length === 0).map(concept => concept.name)]);
        // A composite type or import named 'Time' is not the primitive, so it names no primitive here.
        const primitiveOf = (name: string): string | undefined => application.concepts.find(concept => concept.name === name)?.type ??
            (name === 'Time' && claimsTime(application) ? undefined : name);
        for (const { node, scope } of computed) {
            const found = resolve(node.returnType.name, scope, models);
            validateQueryComputedFields(node, found.length === 1 ? found[0].node.properties : undefined, primitiveOf, context);
        }
        for (const { node, scope } of toned) {
            const [model] = resolve(node.returnType.name, scope, models);
            validateQueryTone(node, model?.node, primitiveOf, context);
        }
        for (const { node, scope, rowFilters } of fixed) {
            const [model] = resolve(node.returnType.name, scope, models);
            validateQueryRowFilters(node, rowFilters, model?.node, primitiveOf, context);
        }
        for (const { node, scope } of filtered) {
            const found = resolve(node.returnType.name, scope, models);
            const model = found.length === 1 ? found[0].node : undefined;
            for (const filter of node.filters) {
                if (filter.matching == null) {
                    if (rejectComputedFieldPath(context, node, filter.name, 'filter', filter.location)) continue;
                    if (isPerformedQuery(node) || !node.returnType.isCollection || filter.source != null || node.by?.name === filter.name || model === undefined || model.properties.some(property => property.name === filter.name)) continue;
                    const path = membershipSuggestion(filter.name, filter.type, model, scalarTypes, propertiesOf);
                    if (path !== undefined) context.error(DiagnosticCodes.QueryFilterTargetsChildCollection, `Query '${node.name}' filter '${filter.name}' has no same-named read-model property; '${path.split('.')[0]}' is a collection: write 'matching ${path} contains ${filter.name}'`, filter.location);
                    continue;
                }
                const leaves = [...comparisons(filter.matching)];
                if (leaves.some(leaf => rejectComputedFieldComparison(context, node, leaf, 'filter', true))) continue;
                if ((leaves.length === 0 || leaves.some(leaf => !isMembership(leaf.left, model))) && !isText(filter.type, textTypes)) {
                    if (!mergedOnly) context.error(DiagnosticCodes.MatchingFilterNeedsText, `Matching filter '${filter.name}' requires a String or String concept`, filter.location);
                    continue;
                }
                for (const leaf of leaves) {
                    const targetsArgument = leaf.leftExpression == null && leaf.right.kind === 'PathExpressionSyntax' && leaf.right.path === filter.name;
                    if (isMembership(leaf.left, model)) {
                        if (!targetsArgument || leaf.operator !== 'Contains' || (model !== undefined && !matchesMember(leaf.left, filter.type, model, scalarTypes, propertiesOf))) {
                            context.error(DiagnosticCodes.MatchingFilterMembershipUnsupported, "Expected collection membership: use '<collection>[.<member>] contains <filter>' with a non-optional collection and a scalar element or member of the filter type", leaf.location);
                        }
                    } else if (!mergedOnly) {
                        const property = model?.properties.find(candidate => candidate.name === leaf.left);
                        if (!targetsArgument || (leaf.operator !== 'Contains' && leaf.operator !== 'StartsWith') || (model !== undefined && (property === undefined || !isText(property.type, textTypes)))) {
                            context.error(DiagnosticCodes.MatchingFilterComparisonUnsupported, "Expected a matching condition comparing a read-model text property to the filter argument with 'contains' or 'starts with'", leaf.location);
                        }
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
            if (table.search == null) continue;
            const { query, parameter, location } = table.search;
            const candidates = resolve(query, scope, queries);
            if (candidates.length !== 1) {
                if (mergedOnly) continue;
                if (candidates.length === 0) context.warning(DiagnosticCodes.UnknownQuery, `Unknown query '${query}' - nothing in scope declares it${nameSuggestionSuffix(query, queries.map(query => query.node.name))}`, location);
                else context.warning(DiagnosticCodes.AmbiguousReference, `Ambiguous query '${query}' - it matches ${candidates.length} declarations equally well (${candidates.map(candidate => candidate.scope.join('.')).join(', ')}); qualify it to say which`, location);
                continue;
            }
            const resolved = candidates[0];
            const matching = resolved.node.filters.find(filter => filter.name === parameter && filter.matching != null)?.matching;
            if (matching == null) {
                if (!mergedOnly) context.error(DiagnosticCodes.TableSearchFilterUnknown, `Search sets '${query}.${parameter}', but query '${query}' has no matching filter '${parameter}'`, location);
            } else {
                const found = resolve(resolved.node.returnType.name, resolved.scope, models);
                const model = found.length === 1 ? found[0].node : undefined;
                const leaves = [...comparisons(matching)];
                if (leaves.length > 0 && leaves.every(leaf => isMembership(leaf.left, model))) {
                    context.error(DiagnosticCodes.TableSearchFilterUnknown, `Search sets '${query}.${parameter}', but query '${query}' requires a text matching filter for '${parameter}'`, location);
                }
            }
            if (!mergedOnly && sources.length > 0 && !sources.some(source => {
                const sourceQueries = resolve(source.query, scope, queries);
                return sourceQueries.length === 1 && sourceQueries[0] === candidates[0];
            })) {
                context.warning(DiagnosticCodes.TableSearchQueryMismatch, `Search sets a filter of query '${query}', which does not supply the rows of table '${table.target}'`, location);
            }
        }
    }
}

const isText = (type: TypeRefSyntax, textTypes: ReadonlySet<string>): boolean => !type.isCollection && textTypes.has(type.name);

type PropertiesOf = (name: string) => readonly PropertySyntax[] | undefined;

function* comparisons(condition: ConditionSyntax): Generator<ComparisonConditionSyntax> {
    if (condition.kind === 'LogicalConditionSyntax') {
        yield* comparisons(condition.left);
        yield* comparisons(condition.right);
    } else yield condition;
}

function isMembership(path: string, model: ReadModelSyntax | undefined): boolean {
    return path.includes('.') || model?.properties.some(property => property.name === path && property.type.isCollection) === true;
}

function matchesMember(path: string, filter: TypeRefSyntax, model: ReadModelSyntax, scalarTypes: ReadonlySet<string>, propertiesOf: PropertiesOf): boolean {
    const [root, member, ...rest] = path.split('.');
    const collection = model.properties.find(property => property.name === root)?.type;
    return !filter.isCollection && scalarTypes.has(filter.name) && collection?.isCollection === true && !collection.isOptional && rest.length === 0 &&
        (member === undefined ? collection.name === filter.name : propertiesOf(collection.name)?.some(property => property.name === member && !property.type.isCollection && property.type.name === filter.name) === true);
}

function membershipSuggestion(name: string, filter: TypeRefSyntax, model: ReadModelSyntax, scalarTypes: ReadonlySet<string>, propertiesOf: PropertiesOf): string | undefined {
    if (filter.isCollection || !scalarTypes.has(filter.name)) return undefined;
    const collections = model.properties.filter(property => property.type.isCollection && !property.type.isOptional);
    const composite = collections.find(property => matchesMember(`${property.name}.${name}`, filter, model, scalarTypes, propertiesOf));
    return composite === undefined ? collections.find(property => property.type.name === filter.name)?.name : `${composite.name}.${name}`;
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
