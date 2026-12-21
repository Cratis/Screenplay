// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { BehaviorSyntax, UsesBehaviorSyntax } from '../Syntax/Interactions';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { pattern } from '../Text/patterns';
import { parseInlineBehavior, parseUsesBehavior } from './InteractionParser';
import { LineReader } from './LineReader';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import type { SourceLine } from './SourceLine';

export type InteractionAttachment = BehaviorSyntax | UsesBehaviorSyntax;
export type FormInteractionAttachments = { readonly name: string; readonly path?: string; readonly attachments: readonly InteractionAttachment[] };
type Owner = ModuleSyntax | FeatureSyntax;
type Attachments = { readonly direct: readonly InteractionAttachment[]; readonly forms: readonly FormInteractionAttachments[] };

// These owners remain opaque in the public syntax projection. Keep just their parsed interaction attachments.
const structural = new WeakMap<Owner, Attachments>();
const named = new WeakMap<ApplicationSyntax, readonly BehaviorSyntax[]>();
const empty: Attachments = { direct: [], forms: [] };
const formHeader = pattern('^form\\s+([A-Za-z_]\\w*)\\s+for\\s+[A-Za-z_]\\w*(?:\\.\\w+)*$');
const submitNavigation = pattern('^on\\s+submit\\s+navigate\\b');

export function namedInteractionBehaviors(application: ApplicationSyntax): readonly BehaviorSyntax[] {
    return named.get(application) ?? (application.behaviors ?? []).filter((behavior, index, all) => all.findIndex(earlier => earlier.name === behavior.name) === index);
}

export function mergeNamedInteractionBehaviors(application: ApplicationSyntax, parts: readonly ApplicationSyntax[]): void {
    named.set(application, firstFile(parts.flatMap(namedInteractionBehaviors), behavior => behavior.name, behavior => behavior.location.path));
}

export function structuralInteractionAttachments(owner: Owner): Attachments {
    return structural.get(owner) ?? empty;
}

export function recordInteractionAttachments<T extends Owner>(owner: T, direct: readonly InteractionAttachment[], forms: readonly FormInteractionAttachments[] = []): T {
    structural.set(owner, { direct, forms });
    return owner;
}

export function mergeInteractionAttachments<T extends Owner>(owner: T, parts: readonly T[]): T {
    const all = parts.map(structuralInteractionAttachments);
    const signature = (attachment: InteractionAttachment) => attachment.kind === 'UsesBehaviorSyntax'
        ? JSON.stringify([attachment.behavior, [...attachment.arguments].sort((left, right) => left.name < right.name ? -1 : left.name > right.name ? 1 : 0).map(argument => [argument.name, argument.value])])
        : JSON.stringify(attachment, (key, value: unknown) => key === 'location' ? undefined : value);
    return recordInteractionAttachments(owner,
        firstFile(all.flatMap(part => part.direct), signature, attachment => attachment.location.path),
        firstFile(all.flatMap(part => part.forms), form => form.name, form => form.path));
}

function firstFile<T, Key>(items: readonly T[], key: (item: T) => Key, path: (item: T) => string | undefined): T[] {
    const owners = new Map<Key, string | undefined>();
    return items.filter(item => {
        const identity = key(item);
        const file = path(item);
        if (owners.has(identity) && owners.get(identity) !== file) return false;
        owners.set(identity, file);
        return true;
    });
}

// The existing parser/input pass owns diagnostics at these sites. Read the same block without reporting a second time.
export function readInteractionAttachment(context: ParserContext, [header, ...body]: readonly SourceLine[]): InteractionAttachment | null {
    const probe = new ParserContext(new LineReader(body), context.path, context.languages);
    probe.sourceOptions = context.sourceOptions;
    return firstWord(header.content) === 'on' ? parseInlineBehavior(probe, header)?.behavior ?? null : parseUsesBehavior(probe, header);
}

export function readFormInteractionAttachments(context: ParserContext, [header, ...body]: readonly SourceLine[]): FormInteractionAttachments | null {
    const match = formHeader.exec(header.content);
    if (match === null) return null;
    const attachments: InteractionAttachment[] = [];
    for (let index = 0; index < body.length;) {
        const directive = body[index];
        let end = index + 1;
        while (end < body.length && body[end].indent > directive.indent) end++;
        const word = firstWord(directive.content);
        if (word === 'uses' || (word === 'on' && !submitNavigation.test(directive.content))) {
            const attachment = readInteractionAttachment(context, body.slice(index, end));
            if (attachment !== null) attachments.push(attachment);
        }
        index = end;
    }
    return { name: match[1], path: header.path, attachments };
}
