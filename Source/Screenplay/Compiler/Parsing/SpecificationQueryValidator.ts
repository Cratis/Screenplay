// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SpecificationSyntax } from '../Syntax/Specifications';
import { FeatureSyntax, SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

const queriesOf = (slice: SliceSyntax) => slice.queries;

export function validateSpecificationQueryActions(declarations: RefusalDeclarations, context: ParserContext): void {
    for (const { slice, scope } of declarations.slices) {
        for (const specification of slice.specifications) validateQueryAction(specification, scope, declarations, context, true);
    }
    for (const module of declarations.application.modules) {
        validateScenarioQueries(module.features, [module.name], declarations, context);
    }
}

function validateScenarioQueries(features: readonly FeatureSyntax[], parent: readonly string[], declarations: RefusalDeclarations, context: ParserContext): void {
    for (const feature of features) {
        const scope = [...parent, feature.name];
        for (const scenario of feature.scenarios ?? []) {
            for (const { body } of scenario.steps) validateQueryAction(body, scope, declarations, context, false);
        }
        validateScenarioQueries(feature.features, scope, declarations, context);
    }
}

function validateQueryAction(specification: SpecificationSyntax, scope: readonly string[], declarations: RefusalDeclarations, context: ParserContext, requiresOutcome: boolean): void {
    validateQueryRejection(specification, context);
    const { whenQuery, thenResults, thenNoResult, thenDenied, thenErrors } = specification;
    if (whenQuery === null) {
        for (const orphan of thenResults) reportOrphan(orphan, context);
        if (thenNoResult !== null) reportOrphan(thenNoResult, context);
        return;
    }

    if (requiresOutcome && thenResults.length === 0 && thenNoResult === null && thenDenied == null && thenErrors.length === 0) {
        context.error(DiagnosticCodes.MismatchedSpecificationQueryResult,
            `'when query ${whenQuery.query}' asserts nothing - add 'then result', 'then no result' or 'then denied'`, whenQuery.location);
    }
    if (thenResults.length > 0 && thenNoResult !== null) {
        context.error(DiagnosticCodes.MismatchedSpecificationQueryResult, 'A query cannot both return results and return nothing', thenNoResult.location);
    }

    const resolved = declarations.resolveInScope(whenQuery.query, scope, queriesOf);
    if (resolved === null) return;
    const query = resolved.node;
    const parameters = [...(query.by === null ? [] : [query.by]), ...(query.byParts ?? []), ...query.filters];
    for (const argument of whenQuery.arguments) {
        if (parameters.some(parameter => parameter.name === argument.property)) continue;
        const names = parameters.length === 0 ? 'none' : parameters.map(parameter => `'${parameter.name}'`).join(', ');
        context.error(DiagnosticCodes.UnknownSpecificationQueryArgument,
            `Query '${whenQuery.query}' takes no argument '${argument.property}' - its parameters are ${names}`, argument.location,
            { ...diagnosticText('query', whenQuery.query), ...diagnosticText('argument', argument.property) });
    }
}

function reportOrphan(orphan: SpecificationSyntax['thenResults'][number] | NonNullable<SpecificationSyntax['thenNoResult']>, context: ParserContext): void {
    context.error(DiagnosticCodes.MismatchedSpecificationQueryResult,
        "A query result is asserted without 'when query' - perform the query first, or assert it with 'then query'", orphan.location);
}

function validateQueryRejection(specification: SpecificationSyntax, context: ParserContext): void {
    const { whenQuery, thenErrors, thenQueries = [] } = specification;
    const queryCount = thenQueries.length + (whenQuery === null ? 0 : 1);
    const hasAction = [specification.when, specification.whenAppended, specification.whenClock, specification.whenTrigger, specification.whenCapture, specification.whenRedelivered].some(action => action != null);
    if (thenErrors.length === 0 || queryCount === 0 || (whenQuery === null && hasAction)) return;
    if (!hasAction && queryCount === 1 && thenErrors.length === 1 && !hasOtherOutcome(specification)) return;
    context.error(DiagnosticCodes.MismatchedSpecificationQueryResult,
        "A query rejection requires exactly one query and one 'then error', no action, and no other outcomes", specification.location);
}

function hasOtherOutcome(specification: SpecificationSyntax): boolean {
    return specification.thenResults.length > 0 || specification.thenNoResult !== null || specification.thenDenied != null
        || specification.thenEvents.length > 0 || specification.thenNoEvents || specification.thenEventsInAnyOrder
        || specification.thenReadModels.length > 0 || (specification.thenAbsentReadModels?.length ?? 0) > 0 || specification.thenReturns != null
        || specification.thenQueries?.some(query => query.results.length > 0) === true;
}
