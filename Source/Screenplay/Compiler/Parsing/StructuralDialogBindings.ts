// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { BehaviorSyntax } from '../Syntax/Interactions';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import { formHeader, formSubmitNavigation } from './FormPatterns';
import { parseInlineBehavior } from './InteractionParser';
import { LineReader } from './LineReader';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

interface FormBindings {
    readonly name: string;
    readonly path?: string;
    readonly behaviors: readonly BehaviorSyntax[];
    readonly onSubmit?: { readonly screen: string; readonly by: string; readonly location: SourceLocation };
    readonly populate?: { readonly query: string; readonly by: string; readonly location: SourceLocation };
}

interface DialogBindings {
    readonly inline: readonly BehaviorSyntax[];
    readonly forms: readonly FormBindings[];
}

type Owner = ModuleSyntax | FeatureSyntax;
const bindings = new WeakMap<Owner, DialogBindings>();
const namedBehaviors = new WeakMap<ApplicationSyntax, readonly BehaviorSyntax[]>();
const empty: DialogBindings = { inline: [], forms: [] };
const keyedFormNavigation = nativePattern(`^on${dotNetWhitespace}+submit${dotNetWhitespace}+navigate${dotNetWhitespace}+to${dotNetWhitespace}+(\\w+(?:\\.\\w+)*)${dotNetWhitespace}+by${dotNetWhitespace}+(\\w+)$`);
const keyedPopulate = nativePattern(`^populate${dotNetWhitespace}+via${dotNetWhitespace}+query${dotNetWhitespace}+(\\w+(?:\\.\\w+)*)${dotNetWhitespace}+by${dotNetWhitespace}+(\\w+)$`);

export function dialogNamedBehaviors(application: ApplicationSyntax): readonly BehaviorSyntax[] {
    return namedBehaviors.get(application) ?? application.behaviors ?? [];
}

export function mergeDialogNamedBehaviors(application: ApplicationSyntax, parts: readonly ApplicationSyntax[]): void {
    const first = new Map<string | null, string | undefined>();
    namedBehaviors.set(application, parts.flatMap(dialogNamedBehaviors).filter(behavior => {
        const path = behavior.location.path;
        if (first.has(behavior.name) && first.get(behavior.name) !== path) return false;
        first.set(behavior.name, path);
        return true;
    }));
}

export function structuralDialogBindings(owner: Owner): DialogBindings {
    return bindings.get(owner) ?? empty;
}

export function recordStructuralDialogBindings<T extends Owner>(owner: T, inline: readonly BehaviorSyntax[], forms: readonly FormBindings[] = []): T {
    bindings.set(owner, { inline, forms });
    return owner;
}

export function mergeStructuralDialogBindings(owner: Owner, parts: readonly Owner[]): void {
    const all = parts.map(structuralDialogBindings);
    const inline: BehaviorSyntax[] = [];
    const signatures = new Map<string, string | undefined>();
    for (const behavior of all.flatMap(part => part.inline)) {
        const signature = JSON.stringify(behavior, (key, value: unknown) => key === 'location' ? undefined : value);
        const path = behavior.location.path;
        if (signatures.has(signature) && signatures.get(signature) !== path) continue;
        signatures.set(signature, path);
        inline.push(behavior);
    }
    const forms: FormBindings[] = [];
    const first = new Map<string, string | undefined>();
    for (const form of all.flatMap(part => part.forms)) {
        if (first.has(form.name) && first.get(form.name) !== form.path) continue;
        first.set(form.name, form.path);
        forms.push(form);
    }
    recordStructuralDialogBindings(owner, inline, forms);
}

// Keep opaque owners out of the public syntax tree. The existing input/continuation pass owns parse diagnostics.
export function readStructuralBehavior(context: ParserContext, lines: readonly SourceLine[]): BehaviorSyntax | undefined {
    const [header, ...body] = lines;
    const probe = new ParserContext(new LineReader(body), context.path, context.languages);
    probe.sourceOptions = context.sourceOptions;
    return parseInlineBehavior(probe, header)?.behavior;
}

export function readFormBindings(context: ParserContext, [header, ...body]: readonly SourceLine[]): FormBindings | undefined {
    const match = formHeader.exec(header.content);
    if (match === null) return undefined;
    const behaviors: BehaviorSyntax[] = [];
    let onSubmit: FormBindings['onSubmit'];
    let populate: FormBindings['populate'];
    let hasPopulate = false;
    let hasSubmit = false;
    for (let index = 0; index < body.length;) {
        const directive = body[index];
        let end = index + 1;
        while (end < body.length && body[end].indent > directive.indent) end++;
        const word = firstWord(directive.content);
        if (word === 'on' && formSubmitNavigation.test(directive.content)) {
            const navigation = hasSubmit ? null : keyedFormNavigation.exec(directive.content);
            hasSubmit = true;
            if (navigation !== null) onSubmit = { screen: navigation[1], by: navigation[2], location: locationOf(directive) };
        } else if (word === 'populate' && !hasPopulate) {
            hasPopulate = true;
            const lookup = keyedPopulate.exec(directive.content);
            if (lookup !== null) populate = { query: lookup[1], by: lookup[2], location: locationOf(directive) };
        } else if (word === 'on') {
            const behavior = readStructuralBehavior(context, body.slice(index, end));
            if (behavior !== undefined) behaviors.push(behavior);
        }
        index = end;
    }
    return { name: match[1], path: header.path, behaviors, onSubmit, populate };
}
