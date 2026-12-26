// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { indentOf, withoutComment } from '../../document-context';

const directive = 'include unmatched joins';
const documentation = 'In a root all block, apply only the all mappings by event source when a join-only event matches no instance. The executable semantic model does not support this directive yet.';
const entry = { label: directive, insertText: directive, documentation };

export function unmatchedJoinCompletion(chain: readonly string[], textBefore: string, textAfter: string) {
    const prefix = textBefore.trimStart();
    if (chain[0] !== 'all' || chain[1] !== 'projection' || !directive.startsWith(prefix) || prefix === directive) return undefined;
    // Accepting the directive also replaces an ending that is already written after the cursor.
    const ending = withoutComment(textAfter).trimEnd();
    const replaceAfterLength = directive.endsWith(ending) ? ending.length : /^\w*/.exec(ending)![0].length;
    return { entry, replaceLength: prefix.length, replaceAfterLength };
}

export function unmatchedJoinHover(word: string, line: string, startColumn: number): string | undefined {
    const offset = startColumn - 1 - indentOf(line);
    if (!['include', 'unmatched', 'joins'].includes(word) || withoutComment(line).trim() !== directive || offset < 0 || offset >= directive.length) return undefined;
    return `**${directive}** — ${documentation}`;
}
