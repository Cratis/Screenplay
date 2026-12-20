// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { StorylineElementKind, StorylineStepSyntax } from '../Syntax/Storylines';
import { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';

type Scopes = readonly (readonly string[])[];

export function validateStorylines(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices'], context: ParserContext): void {
    const storylines = application.storylines ?? [];
    if (storylines.length === 0) return;
    const declarations = storylineDeclarations(application, slices);
    const seen = new Set<string>();
    for (const storyline of storylines) {
        if (storyline.name !== '' && seen.has(storyline.name)) {
            context.error(DiagnosticCodes.DuplicateStoryline, `Storyline '${storyline.name}' is declared more than once`, storyline.location);
        }
        seen.add(storyline.name);
        for (const step of storyline.steps) validateStep(step, declarations, context);
    }
}

function storylineDeclarations(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices']) {
    const byKind = new Map<StorylineElementKind, Map<string, (readonly string[])[]>>();
    const add = (kind: StorylineElementKind, name: string, scope: readonly string[]): void => {
        const names = byKind.get(kind) ?? new Map<string, (readonly string[])[]>();
        byKind.set(kind, names);
        const scopes = names.get(name) ?? [];
        names.set(name, scopes);
        scopes.push(scope);
    };
    const features = (nodes: readonly FeatureSyntax[], parent: readonly string[]): void => {
        for (const feature of nodes) {
            add('Feature', feature.name, parent);
            const scope = [...parent, feature.name];
            for (const screen of feature.screens ?? []) add('Screen', screen.name, scope);
            features(feature.features, scope);
        }
    };
    for (const screen of application.screens ?? []) add('Screen', screen.name, []);
    for (const module of application.modules) {
        add('Module', module.name, []);
        for (const screen of module.screens ?? []) add('Screen', screen.name, [module.name]);
        features(module.features, [module.name]);
    }
    for (const { slice, scope } of slices) {
        add('Slice', slice.name, scope.slice(0, -1));
        for (const command of slice.commands) add('Command', command.name, scope);
        for (const name of new Set(slice.events.map(event => event.name))) add('Event', name, scope);
        for (const model of slice.readModels) add('ReadModel', model.name, scope);
        for (const query of slice.queries) add('Query', query.name, scope);
        for (const screen of slice.screens) add('Screen', screen.name, scope);
        for (const reaction of slice.reactions) add('Reaction', reaction.name, scope);
    }
    return byKind;
}

function validateStep({ elementKind, target, location }: StorylineStepSyntax, declarations: ReadonlyMap<StorylineElementKind, ReadonlyMap<string, Scopes>>, context: ParserContext): void {
    const qualifiers = target.split('.').filter(Boolean);
    const name = qualifiers.pop() ?? '';
    const scopes = declarations.get(elementKind)?.get(name) ?? [];
    const candidates = qualifiers.length === 0 ? scopes : scopes.filter(scope => qualifiers.every((part, index) => part === scope[scope.length - qualifiers.length + index]));
    const kind = elementKind.toLowerCase();
    if (candidates.length === 0) context.warning(DiagnosticCodes.UnknownStorylineElement, `Unknown ${kind} '${target}' - nothing in scope declares it`, location);
    else if (candidates.length > 1) context.warning(DiagnosticCodes.AmbiguousReference, `Ambiguous ${kind} '${target}' - it matches ${candidates.length} declarations equally well (${candidates.map(scope => scope.join('.')).join(', ')}); qualify it to say which`, location);
}
