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

describe('when highlighting a data-bound title', () => {
    it.each(['"Project"', '$strings.project'])('should distinguish the binding after %s', fallback => {
        const line = `  title ${fallback} from data ProjectView.name`;
        const tokens = grammar.tokenizeLine(line, INITIAL).tokens;
        const scopesAt = (word: string) => {
            const offset = line.indexOf(word, line.indexOf(' from') + 1);
            return tokens.find(token => token.startIndex <= offset && token.endIndex > offset)!.scopes;
        };
        scopesAt('from').some(scope => scope.startsWith('keyword.')).should.be.true;
        scopesAt('data').some(scope => scope.startsWith('keyword.')).should.be.true;
        scopesAt('ProjectView.name').some(scope => scope.startsWith('variable.')).should.be.true;
    });
});
