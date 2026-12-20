// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ScreenDirectiveSyntax, ScreenSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import type { RefusalDeclarations } from './RefusalDeclarations';

export interface ScopedScreen {
    readonly screen: ScreenSyntax;
    readonly scope: readonly string[];
    readonly inSlice: boolean;
}

export function scopedScreens(application: ApplicationSyntax, slices: RefusalDeclarations['slices']): ScopedScreen[] {
    const screens: ScopedScreen[] = [];
    const addFree = (free: readonly ScreenSyntax[] | undefined, scope: readonly string[]) => {
        for (const screen of free ?? []) screens.push({ screen, scope, inSlice: false });
    };
    const features = (nodes: readonly FeatureSyntax[], parent: readonly string[]): void => {
        for (const feature of nodes) {
            const scope = [...parent, feature.name];
            addFree(feature.screens, scope);
            features(feature.features, scope);
        }
    };
    addFree(application.screens, []);
    for (const module of application.modules) {
        addFree(module.screens, [module.name]);
        features(module.features, [module.name]);
    }
    for (const { slice, scope } of slices) {
        for (const screen of slice.screens) screens.push({ screen, scope, inSlice: true });
    }
    return screens;
}

export function resolveScreen(reference: string, scope: readonly string[], screens: readonly ScopedScreen[]): ScopedScreen | undefined {
    const parts = reference.split('.').filter(Boolean);
    const name = parts.pop();
    const named = screens.filter(entry => entry.screen.name === name);
    if (parts.length > 0) return single(named.filter(entry => entry.scope.slice(-parts.length).join('.') === parts.join('.')));
    for (let depth = scope.length; depth >= 0; depth--) {
        const matches = named.filter(entry => entry.scope.length >= depth && scope.slice(0, depth).every((part, index) => entry.scope[index] === part));
        if (matches.length > 0) return single(matches);
    }
    return undefined;
}

function single<T>(candidates: readonly T[]): T | undefined {
    return candidates.length === 1 ? candidates[0] : undefined;
}

// The native reference checks descend into sections and template slots, not component slots or contributions.
export function* referenceDirectives(directives: readonly ScreenDirectiveSyntax[]): Generator<ScreenDirectiveSyntax> {
    for (const directive of directives) {
        yield directive;
        if (directive.kind === 'ScreenSectionSyntax') yield* referenceDirectives(directive.directives);
        if (directive.kind === 'ScreenTemplateReferenceSyntax') {
            for (const slot of directive.slots) yield* referenceDirectives(slot.directives);
        }
    }
}
