// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const grammar = JSON.parse(readFileSync(new URL('../syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'));
const rules = (JSON.stringify(grammar).match(/"match":\s*"((?:[^"\\]|\\.)*)"/g) ?? [])
    .map(entry => JSON.parse(`{${entry}}`).match as string);
const groupHeader = (line: string) => rules.filter(rule => rule.startsWith('^(group)')).map(rule => new RegExp(rule).exec(line)).find(match => match !== null);

describe('when highlighting groups', () => {
    it('should highlight a top-level group declaration with a qualified name', () => expect(groupHeader('group corp:Finance')?.slice(1, 3)).toEqual(['group', 'corp:Finance']));
    it('should leave the indented outlet group to the existing keyword rule', () => expect(groupHeader('  group more title "More"')).toBeUndefined());
});
