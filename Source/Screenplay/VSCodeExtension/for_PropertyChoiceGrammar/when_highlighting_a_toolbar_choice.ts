// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { beforeAll, expect, it } from 'vitest';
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

it('should distinguish the picker words from the command input, query and label field', () => {
    const line = '            choose bookId from query Catalog.Available show title';
    const tokens = grammar.tokenizeLine(line, INITIAL).tokens;
    const scopeAt = (word: string) => tokens.find(token => token.startIndex <= line.indexOf(word) && token.endIndex > line.indexOf(word))!.scopes.at(-1);
    expect(['choose', 'from', 'query', 'show'].map(scopeAt)).toEqual(Array(4).fill('keyword.other.screenplay'));
    expect(['bookId', 'Available', 'title'].map(scopeAt)).toEqual(['variable.parameter.screenplay', 'entity.name.type.screenplay', 'variable.other.screenplay']);
});
