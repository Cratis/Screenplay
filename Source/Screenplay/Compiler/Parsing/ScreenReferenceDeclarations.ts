// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import type { ScreenDirectiveSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';

export interface ScopedName {
    readonly name: string;
    readonly scope: readonly string[];
}

export function* scopedFeatures(features: readonly FeatureSyntax[], parent: readonly string[]): Generator<{ feature: FeatureSyntax; scope: readonly string[] }> {
    for (const feature of features) {
        const scope = [...parent, feature.name];
        yield { feature, scope };
        yield* scopedFeatures(feature.features, scope);
    }
}

export function* freeScreens(application: ApplicationSyntax): Generator<{ screen: ScreenSyntax; scope: readonly string[] }> {
    for (const screen of application.screens ?? []) yield { screen, scope: [] };
    for (const module of application.modules) {
        for (const screen of module.screens ?? []) yield { screen, scope: [module.name] };
        for (const { feature, scope } of scopedFeatures(module.features, [module.name])) {
            for (const screen of feature.screens ?? []) yield { screen, scope };
        }
    }
}

export interface ScopedScreen extends ScopedName {
    readonly screen: ScreenSyntax;
    readonly inSlice: boolean;
}

export function scopedScreens(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices']): ScopedScreen[] {
    const free = [...freeScreens(application)].map(({ screen, scope }) => ({ name: screen.name, screen, scope, inSlice: false }));
    return free.concat(slices.flatMap(({ slice, scope }) => slice.screens.map(screen => ({ name: screen.name, screen, scope, inSlice: true }))));
}

export function* screenDirectives(members: readonly ScreenDirectiveSyntax[]): Generator<ScreenDirectiveSyntax> {
    for (const directive of members) {
        yield directive;
        if (directive.kind === 'ScreenSectionSyntax') yield* screenDirectives(directive.directives);
        if (directive.kind === 'ScreenTemplateReferenceSyntax') {
            for (const slot of directive.slots) yield* screenDirectives(slot.directives);
        }
    }
}

interface ScopedReference {
    readonly reference: string;
    readonly scope: readonly string[];
    readonly location: SourceLocation;
}

interface ReferenceKind {
    readonly declarations: readonly ScopedName[];
    readonly code: string;
    readonly kind: string;
}

export function matchingReferences<T extends ScopedName>(reference: string, scope: readonly string[], declarations: readonly T[]): T[] {
    const parts = reference.split('.').filter(Boolean);
    const named = declarations.filter(entry => entry.name === parts.at(-1));
    const qualifiers = parts.slice(0, -1);
    if (qualifiers.length > 0) return named.filter(entry => qualifiers.every((part, index) => entry.scope.at(index - qualifiers.length) === part));
    for (let depth = scope.length; depth > 0; depth--) {
        const visible = named.filter(entry => scope.slice(0, depth).every((part, index) => entry.scope[index] === part));
        if (visible.length > 0) return visible;
    }
    return named;
}

export function reportScopedReference({ reference, scope, location }: ScopedReference, { declarations, code, kind }: ReferenceKind, context: ParserContext): void {
    const matches = matchingReferences(reference, scope, declarations);
    if (matches.length === 0) context.warning(code, `Unknown ${kind} '${reference}' - nothing in scope declares it`, location);
    if (matches.length > 1) {
        const where = matches.map(entry => entry.scope.join('.')).join(', ');
        context.warning(DiagnosticCodes.AmbiguousReference, `Ambiguous ${kind} '${reference}' - it matches ${matches.length} declarations equally well (${where}); qualify it to say which`, location);
    }
}
