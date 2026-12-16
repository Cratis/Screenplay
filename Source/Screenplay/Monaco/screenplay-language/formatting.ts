// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { formatSource } from '@cratis/screenplay-compiler';
import type { editor, languages } from 'monaco-editor';
import type { CompletionOptions } from './completions';
import type { Monaco } from './language';

const owner = 'screenplay-formatting';

export function createFormattingProvider(monaco: Monaco, { application }: CompletionOptions): languages.DocumentFormattingEditProvider {
    const pending = new WeakMap<editor.ITextModel, { dispose(): void }>();

    function clearRefusal(model: editor.ITextModel): void {
        const subscription = pending.get(model);
        if (!subscription) return;
        subscription.dispose();
        pending.delete(model);
        monaco.editor.setModelMarkers(model, owner, []);
    }

    function refuse(model: editor.ITextModel, reason: string): languages.TextEdit[] {
        monaco.editor.setModelMarkers(model, owner, [{
            message: `Screenplay could not format: ${reason}`,
            severity: monaco.MarkerSeverity.Info,
            startLineNumber: 1, startColumn: 1, endLineNumber: 1, endColumn: 1,
        }]);
        pending.set(model, model.onDidChangeContent(() => clearRefusal(model)));
        return [];
    }

    return {
        provideDocumentFormattingEdits(model) {
            clearRefusal(model);
            const symbols = application?.(model);
            if (symbols?.authoringPlacementResolved === false) return refuse(model, "The file's import placement could not be resolved.");
            const source = model.getValue();
            const result = formatSource(source, symbols?.authoringPath ?? model.uri.path, symbols?.authoringPlacement);
            if (!result.success) return refuse(model, result.reason);
            return replacement(model, source, result.text);
        },
    };
}

function replacement(model: editor.ITextModel, source: string, formatted: string): languages.TextEdit[] {
    return formatted === source ? [] : [{ range: model.getFullModelRange(), text: formatted }];
}
