// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { collectContinuationValues } from './ContinuationValues';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { pattern } from '../Text/patterns';
import { firstWord, unescapeIdentifier } from './LineText';
import { parseInlineBehavior, parseUsesBehavior } from './InteractionParser';
import { ParserContext } from './ParserContext';
import { parseDescription } from './DescriptionParser';
import { locationOf, SourceLine } from './SourceLine';

// Typed authoring facts shared by modeled interactions and still-opaque bodies. Never serialized as ESM.
export interface InputUse {
    readonly command: string;
    readonly property: string;
    readonly scope: readonly string[];
    readonly location: SourceLocation;
    readonly isParameter?: boolean;
}

interface InputOwner { command: string; kind: 'form' | 'execute' | 'invokes' | 'other'; indent: number }
const form = pattern('^form\\s+[A-Za-z_]\\w*\\s+for\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)$');
const execution = pattern('^(execute|invokes)\\s+([A-Za-z_]\\w*(?:\\.\\w+)*)$');
const field = pattern('^field\\s+([\\w.]+)(?:\\s|$)');
const argument = pattern('^with\\s+([A-Za-z_]\\w*)\\s+from\\s+.+$');
const mapping = pattern('^(@?[\\w.]+)\\s*=(?!=|>)\\s*.+$');
const parameter = pattern('^parameter\\s+([A-Za-z_]\\w*)(?:\\s+([\\w.]+(?:\\[\\])?))?$');
const actionBoundaries = new Set(['refresh', 'navigate', 'open', 'close', 'set', 'notify', 'confirm', 'raise', 'on', 'when', 'otherwise']);

// Module, feature and form attachments are not retained in the TypeScript tree. Parse them for diagnostics.
export function collectInputUses(context: ParserContext, header: SourceLine): readonly SourceLine[] {
    const word = firstWord(header.content);
    if (word === 'on' || word === 'uses') reportOpaqueAttachment(context, header);
    return collectInputUseFacts(context, header);
}

function readAttachment(context: ParserContext, header: SourceLine): void {
    if (firstWord(header.content) === 'on') parseInlineBehavior(context, header);
    else parseUsesBehavior(context, header);
}

const attachmentHeader = pattern('^(?:uses(?: |$)|on(?: |$)(?!\\s*submit\\s+navigate\\b))');

function reportOpaqueAttachment(context: ParserContext, header: SourceLine): void {
    // Parse at the authored position, but leave the lines in the form's fact scan so 'on submit'
    // continues to see the form command and its form-local values.
    const probe = new ParserContext(context.reader.fork(), context.path, context.languages);
    probe.sourceOptions = context.sourceOptions;
    probe.interactionAncestors = context.interactionAncestors;
    readAttachment(probe, header);
    for (const diagnostic of probe.diagnostics) context.report(diagnostic);
    context.guardedInteractions.push(...probe.guardedInteractions);
    context.interactionUses.push(...probe.interactionUses);
}

// A single forward walk, tracking owners by indentation and skipping fences as opaque text.
// Interaction parsing can run this on a fork without giving a fact collector ownership of its reader.
export function collectInputUseFacts(context: ParserContext, header: SourceLine): readonly SourceLine[] {
    const owners: InputOwner[] = [];
    const parameters = new Set<string>();
    const inputs: InputUse[] = [];
    const isForm = form.test(header.content);
    const isBehavior = firstWord(header.content) === 'behavior';
    let formDescription: string | null = null;
    const recognize = (line: SourceLine): void => {
        while (owners.length > 0 && owners[owners.length - 1].indent >= line.indent) owners.pop();
        const declared = isBehavior && owners.length === 0 ? parameter.exec(line.content) : null;
        if (declared !== null) parameters.add(declared[1]);
        const formMatch = form.exec(line.content);
        const execute = execution.exec(line.content);
        if (formMatch !== null) owners.push({ command: formMatch[1], kind: 'form', indent: line.indent });
        else if (execute !== null) owners.push({ command: execute[2], kind: execute[1] as 'execute' | 'invokes', indent: line.indent });
        else if (actionBoundaries.has(firstWord(line.content))) owners.push({ command: '', kind: 'other', indent: line.indent });
        else {
            const owner = owners.at(-1);
            if (owner === undefined || owner.kind === 'other') return;
            const supplied = (owner.kind === 'form' ? field : owner.kind === 'execute' ? argument : mapping).exec(line.content);
            if (supplied !== null) inputs.push({ command: owner.command, property: unescapeIdentifier(supplied[1]), scope: context.scope, location: locationOf(line) });
        }
    };
    recognize(header);
    const lines = [header];
    for (let child = context.peekChild(header.indent); child !== undefined; child = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        while (owners.length > 0 && owners[owners.length - 1].indent >= child.indent) owners.pop();
        const inFormBody = isForm && owners.at(-1)?.kind === 'form';
        if (inFormBody && firstWord(child.content) === 'description') {
            formDescription = parseDescription(context, child, formDescription, `Form '${header.content.split(pattern('\\s+'))[1]}'`);
        } else if (child.content.startsWith('```')) context.skipFencedBody();
        else {
            if (inFormBody && attachmentHeader.test(child.content)) {
                reportOpaqueAttachment(context, child);
            }
            lines.push(child);
            recognize(child);
        }
    }
    context.continuationValues.push(...collectContinuationValues(lines, context.scope));
    // Parameters may be declared after their bindings; commit facts once their scope is complete.
    for (const input of inputs) context.inputUses.push(parameters.has(input.command) ? { ...input, isParameter: true } : input);
    return lines;
}
