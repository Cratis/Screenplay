// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it, vi } from 'vitest';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { registerCompletions } from '../Completions';

const editor = vi.hoisted(() => ({ provider: undefined as vscode.CompletionItemProvider | undefined }));
vi.mock('vscode', async importOriginal => ({
    ...await importOriginal<typeof import('../vscode.stub')>(),
    CompletionItemKind: { Keyword: 1, Snippet: 2 },
    CompletionItem: class { constructor(readonly label: string, readonly kind: number) {} },
    SnippetString: class { constructor(readonly value: string) {} },
    languages: { registerCompletionItemProvider: (_language: string, provider: vscode.CompletionItemProvider) => { editor.provider = provider; return { dispose() {} }; } },
}));

const directive = 'include unmatched joins';

// The line after accepting the directive, where | marks the cursor. Without a range, VS Code replaces the word before the cursor.
function accept(marked: string): string {
    const cursor = marked.indexOf('|');
    const line = marked.replace('|', '');
    const source = ['module Billing', '  feature Activity', '    slice StateView Audit', '      projection Audit', '        all', line].join('\n');
    const document = { getText: () => source, uri: vscode.Uri.file('/model.play') } as unknown as vscode.TextDocument;
    registerCompletions({ subscriptions: [] } as unknown as vscode.ExtensionContext, { fileOf: () => undefined } as unknown as ApplicationIndex);
    const items = editor.provider!.provideCompletionItems(document, new vscode.Position(5, cursor), {} as never, {} as vscode.CompletionContext) as vscode.CompletionItem[];
    const item = items.find(candidate => candidate.label === directive)!;
    const range = item.range as vscode.Range | undefined;
    const start = range?.start.character ?? cursor - /\w*$/.exec(line.slice(0, cursor))![0].length;
    return line.slice(0, start) + (item.insertText as vscode.SnippetString).value + line.slice(range?.end.character ?? cursor);
}

describe('when accepting unmatched joins in VS Code', () => {
    it.each([
        { typed: 'include unm|', result: directive },
        { typed: 'include un|matched joins', result: directive },
        { typed: 'include un| joins // keep', result: `${directive} // keep` },
    ])('should leave one directive after $typed', ({ typed, result }) => {
        expect(accept(`          ${typed}`)).toEqual(`          ${result}`);
    });
});
