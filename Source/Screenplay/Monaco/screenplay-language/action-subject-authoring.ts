// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

const actionHeader = /^\s*(?:action\s+(?:"(?:[^"\\]|\\.)*"|\$strings\.[\w.]+|[\w.]+)|item\s+\w+\s+action\s+[\w.]+)\s+/;
const navigationHeader = /^\s*item\s+\w+\s+(?:navigate\s+to|dialog\s+screen|dialog)\s+[\w.]+\s+/;

export const toolbarSelectionDocumentation = '`for item` requires one selected row from a collection. The item is disabled without a selection. Pass any parameters explicitly.';

export function subjectClauseContext(line: string): { selectionOnly: boolean; suffix: string } | undefined {
    const navigation = navigationHeader.exec(line);
    if (navigation !== null) return { selectionOnly: true, suffix: line.slice(navigation[0].length) };
    const action = actionHeader.exec(line);
    if (action !== null) return { selectionOnly: false, suffix: line.slice(action[0].length) };
    return undefined;
}

export function actionSubjectHover(line: string, word: string, column: number): string | null {
    const context = subjectClauseContext(line);
    if (context === undefined) return null;
    const match = /^for\s+(item|screen)\b/.exec(context.suffix);
    if (match === null || !['for', match[1]].includes(word)) return null;
    const start = line.length - context.suffix.length;
    if (column - 1 < start || column - 1 >= start + match[0].length) return null;
    if (context.selectionOnly) return match[1] === 'item' ? toolbarSelectionDocumentation : null;
    return match[1] === 'item'
        ? '`for item` uses one nearest data record or selected collection item. Explicit inputs win, followed by compatible same-name fields and one declared nominal identifier/key match. Missing or equally near data is not guessed.'
        : '`for screen` scopes a plain or toolbar action to the screen, without row input filling. A guarded action can inspect a single record, but collection-valued data warns and does not choose a row.';
}
