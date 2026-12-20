// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { GuardedInteractionAlternative } from './GuardedInteractionAlternative';
import { InteractionExecution } from './InteractionExecution';
import { dotNetWhitespace, nativePattern, pattern } from '../Text/patterns';
import { parseCondition } from './ConditionParser';
import { validateCondition } from './GuardedActionParser';
import { firstWord } from './LineText';
import { LineReader } from './LineReader';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

// Authoring facts for the interactions, separate from their syntax.
export interface InteractionAncestor {
    readonly keyword: string;
    readonly location: SourceLocation;
}

export interface GuardedInteractionBinding {
    readonly location: SourceLocation;
    readonly ancestors: readonly InteractionAncestor[];
    readonly alternatives: readonly GuardedInteractionAlternative[];
    readonly otherwise: readonly InteractionExecution[];
}

const screenTemplate = pattern(`^screen${dotNetWhitespace}+template(?:${dotNetWhitespace}|$)`);

// Capture attachment ancestry before parsing consumes opaque bodies. Fenced code is not Screenplay.
export function interactionAncestry(lines: readonly SourceLine[]): ReadonlyMap<number, readonly InteractionAncestor[]> {
    const result = new Map<number, readonly InteractionAncestor[]>();
    const ancestors: SourceLine[] = [];
    let fenced = false;
    for (const line of lines) {
        if (line.content.startsWith('```')) {
            fenced = !fenced;
            continue;
        }
        if (fenced || line.content.length === 0 || line.content.startsWith('//')) continue;
        while (ancestors.length > 0 && ancestors[ancestors.length - 1].indent >= line.indent) ancestors.pop();
        if (['on', 'uses'].includes(firstWord(line.content))) result.set(line.number, ancestors.map(ancestor => ({ keyword: screenTemplate.test(ancestor.content) ? 'screen template' : firstWord(ancestor.content), location: locationOf(ancestor) })));
        ancestors.push(line);
    }
    return result;
}

export const inlineInteractionAlternative = pattern(`^when${dotNetWhitespace}+([^\\n]+)${dotNetWhitespace}+execute${dotNetWhitespace}+([A-Za-z_]\\w*(?:\\.\\w+)*)$`);
export const usesBehaviorHeader = nativePattern(`^uses${dotNetWhitespace}+([A-Za-z_]\\w*)$`);

export function reportLegacyGuard(context: ParserContext, line: SourceLine, text: string): void {
    const probe = new ParserContext(new LineReader([]));
    probe.sourceOptions = context.sourceOptions;
    const condition = parseCondition(probe, text, locationOf(line), true);
    if (condition !== null) validateCondition(probe, condition);
    const message = "Opaque 'where' on click, double click and select is deprecated; use block-form 'when' item conditions";
    if (condition !== null && probe.diagnostics.length === 0) context.warning(DiagnosticCodes.LegacyInteractionWhere, message, locationOf(line));
    else context.information(DiagnosticCodes.LegacyInteractionWhere, message, locationOf(line));
}
