// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import type { editor, languages, Position } from 'monaco-editor';
import { createCompletionProvider } from '../completions';
import type { Monaco } from '../language';
import { CompletionProvider } from '../sub-languages/projection/CompletionProvider';
import { planCompletions } from '../completion-planner';
import { hoverContent } from '../hover-content';
import { validateLines } from '../validation';

const projection = ['module Billing', '  feature Activity', '    slice StateView Audit', '      projection Audit'];
const directive = 'include unmatched joins';

class Range {
    constructor(readonly startLineNumber: number, readonly startColumn: number, readonly endLineNumber: number, readonly endColumn: number) {}
}

const monaco = {
    Range,
    languages: {
        CompletionItemKind: {},
        CompletionItemInsertTextRule: { InsertAsSnippet: 4 },
    },
} as unknown as Monaco;

// The line after accepting the directive, where | marks the cursor.
function accept(provider: languages.CompletionItemProvider, before: string[], marked: string): string {
    const cursor = marked.indexOf('|');
    const line = marked.replace('|', '');
    const lines = [...before, line];
    const typed = /\w*$/.exec(line.slice(0, cursor))![0];
    const model = {
        getLinesContent: () => lines,
        getLineContent: (lineNumber: number) => lines[lineNumber - 1],
        getWordAtPosition: () => null,
        getWordUntilPosition: () => ({ word: typed, startColumn: cursor - typed.length + 1, endColumn: cursor + 1 }),
    } as unknown as editor.ITextModel;
    const position = { lineNumber: lines.length, column: cursor + 1 } as Position;
    const result = provider.provideCompletionItems(model, position, undefined!, undefined!) as languages.CompletionList;
    const suggestion = result.suggestions.find(candidate => candidate.label === directive)!;
    const range = suggestion.range as Range;
    return line.slice(0, range.startColumn - 1) + suggestion.insertText + line.slice(range.endColumn - 1);
}

describe('when authoring unmatched joins', () => {
    it.each([
        { scope: ['        all'], line: '          include unm', offered: true },
        { scope: ['        every'], line: '          include unm', offered: false },
        { scope: ['        children entries identified by id', '          all'], line: '            include unm', offered: false },
    ])('should offer the directive only in a root all block: $scope', ({ scope, line, offered }) => {
        const lines = [...projection, ...scope, line];
        const plan = planCompletions(lines, lines.length - 1, line);
        expect(plan.kind === 'entries' && plan.entries.some(entry => entry.label === directive)).toEqual(offered);
    });

    describe.each([
        { name: 'a document', provider: createCompletionProvider(monaco), before: [...projection, '        all'], indent: '          ' },
        { name: 'a projection', provider: new CompletionProvider() as languages.CompletionItemProvider, before: ['projection Audit => Entry', '  all'], indent: '    ' },
    ])('and accepting the directive in $name', ({ provider, before, indent }) => {
        it.each([
            { typed: 'include unm|', result: directive },
            { typed: 'include un|matched joins', result: directive },
            { typed: 'include un| joins', result: directive },
            { typed: 'inc| unmatched joins', result: directive },
            { typed: 'include un|mat', result: directive },
            { typed: 'include un|matched joins // keep', result: `${directive} // keep` },
        ])('should leave one directive after $typed', ({ typed, result }) => {
            expect(accept(provider, before, indent + typed)).toEqual(indent + result);
        });
    });

    it('should describe the directive on hover', () => {
        const lines = [...projection, '        all', `          ${directive}`];
        expect(hoverContent(lines, lines.length - 1, 'unmatched', 19, 28)).toContain(directive);
    });

    it('should report a repeated directive', () => {
        const lines = [...projection, '        all', `          ${directive}`, `          ${directive}`];
        expect(validateLines(lines).filter(issue => issue.code === 'PLAY1264')).toHaveLength(1);
    });
});
