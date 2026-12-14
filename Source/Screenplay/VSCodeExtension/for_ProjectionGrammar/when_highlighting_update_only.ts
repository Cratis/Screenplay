// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { expect, it } from 'vitest';

const grammar = JSON.parse(readFileSync(new URL('../syntaxes/screenplay.tmLanguage.json', import.meta.url), 'utf8'));
const rules = grammar.repository['projection-block'].patterns.filter((rule: { captures?: Record<string, { name: string }> }) => rule.captures?.['3']?.name === 'keyword.other.screenplay');
const suffix = (line: string) => rules.flatMap((rule: { match: string }) => new RegExp(rule.match).exec(line)?.[3] ?? []);

it.each([
    ['  from PaymentRecorded key invoiceId update only', ['update only']],
    ['  from PaymentRecorded key invoiceId', []],
    ['  paid = "update only"', []],
])('should highlight the suffix only in a keyed from header: %s', (line, expected) => expect(suffix(line)).toEqual(expected));
