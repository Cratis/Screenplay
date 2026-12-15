// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, it } from 'vitest';

const grammar = JSON.parse(readFileSync(new URL('../syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'));
const rules = grammar.repository.keywords.patterns as { match: string; captures?: Record<string, { name: string }> }[];

function keywordsOn(line: string): string[] {
    for (const rule of rules) {
        const match = new RegExp(rule.match).exec(line);
        if (match && rule.captures) {
            return Object.keys(rule.captures).map(Number).filter(group => match[group] !== undefined && rule.captures![group].name === 'keyword.other.screenplay').map(group => match[group]);
        }
    }
    return [];
}

describe('when highlighting screen dialogs', () => {
    it.each([
        ['          open dialog screen InvoiceDetails', ['open', 'dialog', 'screen']],
        ['          item details dialog screen InvoiceDetails', ['item', 'dialog', 'screen']],
    ])('should highlight the screen dialog keywords in %s', (line, tokens) => {
        keywordsOn(line).should.deep.equal(tokens);
    });
});
