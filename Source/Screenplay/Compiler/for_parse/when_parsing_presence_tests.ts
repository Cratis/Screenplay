// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';

const source = (condition: string) => `module Billing
  feature Invoices
    slice StateChange ChangeStatus
      command ChangeStatus
        id String identifier
        note String optional
        produces when ${condition}
          NoteAdded
            note = note
      event NoteAdded
        note String
`;

describe('presence tests', () => {
    it.each([
        ['note != null', 'NotEqual'],
        ['note == null', 'Equal'],
    ])('should parse %s as a comparison with the null literal', (condition, operator) => {
        const parsed = parse(source(condition));

        expect(parsed.diagnostics).toEqual([]);
        expect(parsed.value.modules[0].features[0].slices[0].commands[0].produces[0].when).toMatchObject({
            kind: 'ComparisonConditionSyntax',
            left: 'note',
            operator,
            right: { kind: 'LiteralExpressionSyntax', value: null },
        });
    });
});
