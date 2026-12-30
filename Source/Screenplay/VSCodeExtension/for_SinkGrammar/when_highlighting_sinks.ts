// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { beforeAll, describe, it } from 'vitest';
import { Registry, parseRawGrammar, INITIAL, type IGrammar, type IToken } from 'vscode-textmate';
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

const document = [
    'sink Reporting for readmodels',
    'sink People for graphs',
    'service CustomersApi http',
    '  allow writes',
    '  operation PutCustomer upsert PUT /customers/{key}',
    'sink Customers for readmodels',
    '  external CustomersApi',
    '    upsert PutCustomer',
    '    replay allowed',
    'module M',
    '  feature F',
    '    slice StateView S',
    '      readmodel Revenue',
    '        sink Reporting',
    '        month Month',
    '      graph Organization',
    '        sink People',
    '    idempotent',
    '  managed identity scope "api://x/.default" client "abc"',
    '    header X-Key secret "api-key"',
    '      capture C',
    '        source api',
    '          response data.items',
    '          paging token meta.cursor as after',
    '          pages 20',
];

describe('when highlighting sinks', () => {
    let lines: IToken[][];
    beforeAll(() => {
        let state = INITIAL;
        lines = document.map(line => {
            const result = grammar.tokenizeLine(line, state);
            state = result.ruleStack;
            return result.tokens;
        });
    });
    const scopesAt = (line: number, column: number): string[] => lines[line].find(token => token.startIndex <= column && token.endIndex > column)!.scopes;
    const isKeyword = (line: number, word: string): boolean => scopesAt(line, document[line].indexOf(word)).some(scope => scope.startsWith('keyword.'));

    it('should highlight a sink declaration', () => {
        isKeyword(0, 'sink').should.be.true;
        isKeyword(0, 'readmodels').should.be.true;
        isKeyword(1, 'graphs').should.be.true;
    });

    it('should highlight the directive in a read model and a graph', () => {
        isKeyword(13, 'sink').should.be.true;
        isKeyword(16, 'sink').should.be.true;
    });

    it('should highlight a service declaration', () => {
        isKeyword(2, 'service').should.be.true;
        isKeyword(3, 'writes').should.be.true;
    });

    it('should highlight the external block of a sink', () => {
        isKeyword(6, 'external').should.be.true;
        isKeyword(7, 'upsert').should.be.true;
        isKeyword(8, 'replay').should.be.true;
        isKeyword(8, 'allowed').should.be.true;
    });

    it('should highlight the idempotency line of an operation', () => {
        isKeyword(17, 'idempotent').should.be.true;
    });

    it('should highlight a managed identity', () => {
        isKeyword(18, 'managed').should.be.true;
    });

    it('should highlight the paging settings of an API capture source', () => {
        isKeyword(22, 'response').should.be.true;
        isKeyword(23, 'paging').should.be.true;
        isKeyword(23, 'token').should.be.true;
        isKeyword(24, 'pages').should.be.true;
    });

    it('should not highlight the sink name as a keyword', () => {
        isKeyword(0, 'Reporting').should.be.false;
    });
});
