// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const grammar = JSON.parse(readFileSync(new URL('../syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'));
const rules = (JSON.stringify(grammar).match(/"match":\s*"((?:[^"\\]|\\.)*)"/g) ?? [])
    .map(entry => JSON.parse(`{${entry}}`).match as string);
const exec = (keyword: string, line: string) => rules.filter(rule => rule.includes(`(${keyword})`)).map(rule => new RegExp(rule).exec(line)).find(match => match !== null);

describe('when highlighting roles', () => {
    it('should highlight a role declaration', () => expect(exec('role', 'role Maintainer')?.slice(1, 3)).toEqual(['role', 'Maintainer']));
    it('should highlight a role another system owns that a role carries', () => expect(exec('carries', '  carries cratis-identity:access-administrator')?.slice(1, 3)).toEqual(['carries', 'cratis-identity:access-administrator']));
    it('should highlight a role only the operator may assign', () => expect(exec('operator', '  operator only')?.slice(1, 3)).toEqual(['operator', 'only']));
});
