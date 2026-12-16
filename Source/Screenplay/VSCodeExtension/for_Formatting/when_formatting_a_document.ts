// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type * as vscode from 'vscode';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { registerFormatting } from '../Formatting';
import { languages, Range, Uri, window } from '../vscode.stub';

const formatted = 'type Record\r\n  name String';

describe('when formatting a VS Code document', () => {
    const register = vi.spyOn(languages, 'registerDocumentFormattingEditProvider');
    const status = vi.spyOn(window, 'setStatusBarMessage');

    beforeEach(() => {
        vi.clearAllMocks();
        registerFormatting({ subscriptions: [] } as unknown as vscode.ExtensionContext);
    });

    it.each([
        { source: 'type Record\r\n   name   String', text: formatted, refused: false },
        { source: formatted, text: undefined, refused: false },
        { source: 'type Record\r\n   ???', text: undefined, refused: true },
    ])('should edit only when safe and necessary and report refusals ($source)', async ({ source, text, refused }) => {
        const secondLine = source.split('\r\n')[1];
        const document = { getText: () => source, lineCount: 2, lineAt: () => ({ lineNumber: 1, text: secondLine }), uri: Uri.file('/record.play') } as unknown as vscode.TextDocument;
        const edits = text === undefined ? [] : [{ range: new Range(0, 0, 1, secondLine.length), newText: text }];
        const [selector, registered] = register.mock.lastCall!;
        expect(selector).toBe('screenplay');
        const provider = registered as vscode.DocumentFormattingEditProvider;
        expect(await provider.provideDocumentFormattingEdits(document, {} as never, {} as never)).toEqual(edits);
        expect(status).toHaveBeenCalledTimes(refused ? 1 : 0);
        if (refused) expect(status.mock.lastCall?.[0]).toMatch(/PLAY\d+/);
    });
});
