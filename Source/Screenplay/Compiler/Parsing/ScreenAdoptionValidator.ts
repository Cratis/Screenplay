// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { ScreenNeedSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ShapeSyntax, UsesScreenSyntax } from '../Syntax/Shapes';
import { declarationGroups } from './DeclarationGroups';
import type { ParserContext } from './ParserContext';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { ScreenProvisionValidator, screenNeedName } from './ScreenProvisionValidator';
import { matchingReferences, reportScopedReference, scopedScreens, screenDirectives, type ScopedScreen } from './ScreenReferenceDeclarations';

export function validateScreenAdoption(declarations: RefusalDeclarations, context: ParserContext): void {
    const { application, slices } = declarations;
    const screens = scopedScreens(application, slices);
    reportDuplicateDeclarations(application.shapes ?? [], screens, context);
    const needs = new Map(screens.map(({ screen }) => [screen, [...screenDirectives(screen.directives)].filter(directive => directive.kind === 'ScreenNeedSyntax')]));
    for (const [screen, entries] of needs) {
        for (const duplicate of duplicates(entries, screenNeedName)) {
            context.error(DiagnosticCodes.DuplicateScreenNeed,
                `Screen '${screen.name}' needs '${screenNeedName(duplicate)}' more than once - tell the needs apart with 'data ${duplicate.type.name}[] as <alias>'`, duplicate.location);
        }
    }

    const adopted = new Set<ScreenSyntax>();
    const validator = new ScreenProvisionValidator(declarations, context);
    for (const { slice, scope } of slices) {
        const adoptions = new Map<ScreenSyntax, SourceLocation>(slice.screens.map(screen => [screen, screen.location]));
        const provided = new Map<ScreenSyntax, ReadonlySet<string>>();
        for (const adoption of slice.usedScreens ?? []) {
            const screen = resolveAdoption(adoption, scope, screens, context);
            if (screen === undefined) continue;
            if (provided.has(screen)) {
                context.error(DiagnosticCodes.DuplicateScreenAdoption, `Slice '${slice.name}' adopts screen '${adoption.screen}' more than once - adopt it once and put every provision under that line`, adoption.location);
                continue;
            }
            if (!adoptions.has(screen)) adoptions.set(screen, adoption.location);
            provided.set(screen, checkProvisions({ validator, scope, context }, { screen, needs: needs.get(screen)! }, adoption));
        }
        reportUnprovidedNeeds(slice.name, adoptions, needs, provided, context);
        for (const screen of adoptions.keys()) adopted.add(screen);
    }
    for (const { screen, inSlice } of screens) {
        if (!inSlice && !adopted.has(screen)) context.information(DiagnosticCodes.DesignOnlyScreen,
            `Screen '${screen.name}' is not adopted by any slice - it is design-only until a slice adds 'uses screen ${screen.name}'`, screen.location);
    }
}

function reportDuplicateDeclarations(shapes: readonly ShapeSyntax[], screens: readonly ScopedScreen[], context: ParserContext): void {
    for (const duplicate of duplicates(shapes, shape => shape.name)) {
        context.error(DiagnosticCodes.DuplicateShape, `Duplicate shape '${duplicate.name}' - a shape is declared once`, duplicate.location);
    }
    for (const { screen } of duplicates(screens.filter(entry => !entry.inSlice), entry => JSON.stringify([entry.name, entry.scope]))) {
        context.error(DiagnosticCodes.DuplicateScreen, `Duplicate screen '${screen.name}' - a screen is declared once in a scope`, screen.location);
    }
}

function* duplicates<T>(values: readonly T[], keyOf: (value: T) => string): Generator<T> {
    for (const group of declarationGroups(values, keyOf)) yield* group.slice(1);
}

function resolveAdoption(adoption: UsesScreenSyntax, scope: readonly string[], screens: readonly ScopedScreen[], context: ParserContext): ScreenSyntax | undefined {
    if (adoption.screen.length === 0) return undefined;
    const matches = matchingReferences(adoption.screen, scope, screens);
    if (matches.length === 1) return matches[0].screen;
    reportScopedReference({ reference: adoption.screen, scope, location: adoption.location },
        { declarations: screens, code: DiagnosticCodes.UnknownScreen, kind: 'screen' }, context);
    return undefined;
}

function reportUnprovidedNeeds(slice: string, adoptions: ReadonlyMap<ScreenSyntax, SourceLocation>, needs: ReadonlyMap<ScreenSyntax, readonly ScreenNeedSyntax[]>, provided: ReadonlyMap<ScreenSyntax, ReadonlySet<string>>, context: ParserContext): void {
    for (const [screen, location] of adoptions) {
        const missing = [...new Set(needs.get(screen)!.map(screenNeedName))].filter(need => !provided.get(screen)?.has(need));
        for (const need of missing) context.warning(DiagnosticCodes.UnprovidedScreenNeed,
            `Screen '${screen.name}' needs '${need}' and slice '${slice}' does not provide it - add 'data ${need} via query <Query>' under 'uses screen ${screen.name}'`, location);
    }
}

interface AdoptionContext {
    readonly validator: ScreenProvisionValidator;
    readonly scope: readonly string[];
    readonly context: ParserContext;
}

interface NeededScreen {
    readonly screen: ScreenSyntax;
    readonly needs: readonly ScreenNeedSyntax[];
}

function checkProvisions({ validator, scope, context }: AdoptionContext, { screen, needs }: NeededScreen, adoption: UsesScreenSyntax): ReadonlySet<string> {
    const provided = new Set<string>();
    const sources = [...screenDirectives(screen.directives)].filter(directive => directive.kind === 'ScreenDataSyntax');
    for (const provision of adoption.provisions) {
        const need = needs.find(candidate => screenNeedName(candidate) === provision.need);
        if (need === undefined) {
            if (sources.some(source => source.type.name === provision.need)) {
                context.error(DiagnosticCodes.ProvisionOverridesScreenSource, `Screen '${screen.name}' already sources '${provision.need}' with its own 'data ${provision.need} via query' - a provision never overrides a source the screen resolves`, provision.location);
            } else {
                const detail = needs.length === 0 ? ' - it declares no data needs' : ` - it needs ${needs.map(candidate => `'${screenNeedName(candidate)}'`).join(', ')}`;
                context.error(DiagnosticCodes.UnknownScreenNeed, `Screen '${screen.name}' does not need '${provision.need}'${detail}`, provision.location);
            }
            continue;
        }
        if (provided.has(provision.need)) {
            context.error(DiagnosticCodes.DuplicateScreenProvision, `Need '${provision.need}' of screen '${screen.name}' is provided more than once`, provision.location);
            continue;
        }
        provided.add(provision.need);
        validator.validate(screen, need, provision, scope);
    }
    return provided;
}
