// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import type { Token } from 'monaco-editor';
import { createTokensProvider } from '../tokens';

describe('when highlighting a scenario', () => {
    it('should highlight steps only inside the scenario', async () => {
        const compilerPath = 'monaco-editor/esm/vs/editor/standalone/common/monarch/monarchCompile.js';
        const lexerPath = 'monaco-editor/esm/vs/editor/standalone/common/monarch/monarchLexer.js';
        const { compile } = await import(compilerPath);
        const { MonarchTokenizer } = await import(lexerPath);
        const tokenizer = new MonarchTokenizer({}, {}, 'screenplay', compile('screenplay', createTokensProvider([])), {
            getValue: () => 20000,
            onDidChangeConfiguration: () => ({ dispose() {} }),
        });
        try {
            let state = tokenizer.getInitialState();
            for (const [line, word, type] of [
                ['    step String', 'step', 'identifier.play'],
                ['    scenario Delivery', 'scenario', 'keyword.play'],
                ['      step Placing', 'step', 'keyword.play'],
                ['        when PlaceOrder', 'when', 'keyword.play'],
                ['', undefined, undefined],
                ['      step Paying', 'step', 'keyword.play'],
                ['    slice StateChange Place', 'slice', 'keyword.play'],
                ['      step String', 'step', 'identifier.play'],
            ] as const) {
                const result = tokenizer.tokenize(line, true, state);
                state = result.endState;
                if (word === undefined) continue;
                const token = (result.tokens as Token[]).filter(token => token.offset <= line.indexOf(word)).at(-1)!;
                expect(token.type, line).toBe(type);
            }
        } finally {
            tokenizer.dispose();
        }
    });
});
