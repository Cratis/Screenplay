// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const grammar = JSON.parse(readFileSync(new URL('../syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'));
const rules = (JSON.stringify(grammar).match(/"match":\s*"((?:[^"\\]|\\.)*)"/g) ?? [])
    .map(entry => JSON.parse(`{${entry}}`).match as string);
const exec = (keyword: string, line: string) => rules.filter(rule => rule.includes(`(${keyword})`)).map(rule => new RegExp(rule).exec(line)).find(match => match !== null);

describe('when highlighting rehearsals', () => {
    it('should highlight a rehearsal with a hyphenated name', () => expect(exec('rehearsal', 'rehearsal Load-Test')?.slice(1, 3)).toEqual(['rehearsal', 'Load-Test']));
    it('should highlight the audience a rehearsal grants', () => expect(exec('grants', '  grants Preview')?.slice(1, 3)).toEqual(['grants', 'Preview']));
    it('should highlight the part a rehearsal suspends', () => expect(exec('suspends', '  suspends Payments/Settlement')?.slice(1, 3)).toEqual(['suspends', 'Payments/Settlement']));
    it('should highlight who may override availability in a rehearsal', () => expect(exec('overrides', '  overrides widen for Testers and not Preview')?.slice(1, 4)).toEqual(['overrides', 'widen', 'for']));
    it('should highlight a narrowing override', () => expect(exec('overrides', '  overrides narrow for Testers')?.slice(1, 4)).toEqual(['overrides', 'narrow', 'for']));
    it('should highlight a setting from a secret in a rehearsal', () => {
        const match = exec('setting', '  setting apiKey in Staging from secret PartnerSandboxKey')!;
        expect([match[1], match[2], match[3], match[4], match[7]]).toEqual(['setting', 'apiKey', 'in', 'Staging', 'PartnerSandboxKey']);
    });
    it('should highlight a literal setting in a rehearsal', () => {
        const match = exec('setting', '  setting baseUrl in Staging = "https://sandbox.partner.com"')!;
        expect([match[1], match[2], match[3], match[4]]).toEqual(['setting', 'baseUrl', 'in', 'Staging']);
    });
});
