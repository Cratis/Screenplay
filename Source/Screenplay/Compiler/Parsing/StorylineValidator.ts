// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import type { StorylineElementKind } from '../Syntax/Storylines';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import { freeScreens, reportScopedReference, scopedFeatures, type ScopedName } from './ScreenReferenceDeclarations';
import { storylineStepKeywords } from './StorylineParser';

export function validateStorylines(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices'], context: ParserContext): void {
    const storylines = application.storylines ?? [];
    if (storylines.length === 0) return;
    const declarations = collectDeclarations(application, slices);
    const seen = new Set<string>();
    for (const storyline of storylines) {
        if (storyline.name !== '' && seen.has(storyline.name)) {
            context.error(DiagnosticCodes.DuplicateStoryline, `Storyline '${storyline.name}' is declared more than once`, storyline.location);
        }
        seen.add(storyline.name);
        for (const step of storyline.steps) {
            const keyword = Object.keys(storylineStepKeywords).find(key => storylineStepKeywords[key] === step.elementKind)!;
            reportScopedReference({ reference: step.target, scope: [], location: step.location },
                { declarations: declarations[step.elementKind], code: DiagnosticCodes.UnknownStorylineElement, kind: keyword }, context);
        }
    }
}

function collectDeclarations(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices']): Record<StorylineElementKind, ScopedName[]> {
    const declarations: Record<StorylineElementKind, ScopedName[]> = { Module: [], Feature: [], Slice: [], Command: [], Event: [], ReadModel: [], Query: [], Screen: [], Reaction: [] };
    for (const module of application.modules) {
        declarations.Module.push({ name: module.name, scope: [] });
        for (const { feature, scope } of scopedFeatures(module.features, [module.name])) {
            declarations.Feature.push({ name: feature.name, scope: scope.slice(0, -1) });
        }
    }
    for (const { screen, scope } of freeScreens(application)) declarations.Screen.push({ name: screen.name, scope });
    for (const { slice, scope } of slices) {
        declarations.Slice.push({ name: slice.name, scope: scope.slice(0, -1) });
        add(declarations.Command, scope, slice.commands);
        add(declarations.Event, scope, [...new Set(eventDeclarations(slice).map(event => event.name))].map(name => ({ name })));
        add(declarations.ReadModel, scope, slice.readModels ?? []);
        add(declarations.Query, scope, slice.queries);
        add(declarations.Screen, scope, slice.screens);
        add(declarations.Reaction, scope, slice.reactions);
    }
    return declarations;
}

function add(destination: ScopedName[], scope: readonly string[], declarations: readonly { readonly name: string }[]): void {
    for (const { name } of declarations) destination.push({ name, scope });
}
