// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, it } from 'vitest';

const grammar = JSON.parse(readFileSync(new URL('../syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'));
const declaration = grammar.repository['platform-declaration'];
const match = new RegExp(declaration.match);

const scopedWords = (line: string): [string, string][] => {
    const tokens = match.exec(line);
    if (tokens === null) return [];
    return Object.entries(declaration.captures as Record<string, { name: string }>).map(([group, capture]) => [tokens[Number(group)], capture.name]);
};

describe('when highlighting the platform preset', () => {
    it.each(['standard', 'standard-oauth'])('should scope the root keyword and %s preset', preset => {
        grammar.patterns.some((pattern: { include: string }) => pattern.include === '#platform-declaration').should.equal(true);
        scopedWords(`platform ${preset}`).should.deep.equal([['platform', 'keyword.control.screenplay'], [preset, 'keyword.other.screenplay']]);
    });

    it('should leave UI platform targets and property names alone', () => {
        ['  target platform web', '  platform standard', '    platform String'].flatMap(scopedWords).should.deep.equal([]);
    });
});
