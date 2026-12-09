// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { beforeAll, describe, it } from 'vitest';
import { Registry, parseRawGrammar, INITIAL, type IGrammar } from 'vscode-textmate';
import { loadWASM, OnigScanner, OnigString } from 'vscode-oniguruma';

let grammar: IGrammar;
beforeAll(async () => {
    const require = createRequire(import.meta.url);
    const wasm = readFileSync(require.resolve('vscode-oniguruma/release/onig.wasm'));
    await loadWASM(wasm.buffer.slice(wasm.byteOffset, wasm.byteOffset + wasm.byteLength));
    const registry = new Registry({
        onigLib: Promise.resolve({ createOnigScanner: patterns => new OnigScanner(patterns), createOnigString: text => new OnigString(text) }),
        loadGrammar: async scope => scope === 'source.screenplay' ? parseRawGrammar(readFileSync(new URL('../syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'), 'screenplay.json') : null,
    });
    grammar = (await registry.loadGrammar('source.screenplay'))!;
});

it('should distinguish the fixed filter argument and its assignment operator', () => {
    const line = '          filter archived = false';
    const tokens = grammar.tokenizeLine(line, INITIAL).tokens;
    const scopesAt = (word: string) => tokens.find(token => token.startIndex <= line.indexOf(word) && token.endIndex > line.indexOf(word))!.scopes;
    scopesAt('archived').some(scope => scope.startsWith('variable.parameter.')).should.equal(true);
    scopesAt('=').some(scope => scope.startsWith('keyword.operator.assignment.')).should.equal(true);
});

describe('when highlighting a query tone', () => {
    it.each([
        ['        tone dueState', 'tone', true],
        ['          danger "Overdue" when dueDate < today', 'danger', true],
        ['          otherwise success "Not due"', 'success', true],
        ['        tone String', 'tone', false],
    ] as const)('should identify contextual keywords in %s', (line, word, keyword) => {
        const position = line.indexOf(word);
        const token = grammar.tokenizeLine(line, INITIAL).tokens.find(entry => entry.startIndex <= position && entry.endIndex > position)!;
        token.scopes.some(scope => scope.startsWith('keyword.')).should.equal(keyword);
    });
});
