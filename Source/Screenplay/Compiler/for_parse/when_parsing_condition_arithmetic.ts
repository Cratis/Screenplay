// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { parse } from '../ScreenplayCompiler';
import { toSyntaxJson } from '../Syntax/SyntaxJson';

const prefix = `module Inventory
  feature Reservations
    slice StateChange Reserve
      command Reserve
        capacity Int
        requested Int
        held Int`;

describe('condition arithmetic', () => {
    it.each([
        '          require capacity > 0 and (capacity - requested - held >= 0)',
        '          require (capacity - requested - held >= 0) and capacity > 0',
    ])('keeps a grouped arithmetic comparison on the syntax wire: %s', rule => {
        const parsed = parse(`${prefix}\n        validate\n${rule}\n            message "Unavailable"\n`);
        expect(parsed.diagnostics).toEqual([]);
        const wire = JSON.stringify(toSyntaxJson(parsed.value));
        expect(wire).toContain('"kind":"ArithmeticExpressionSyntax"');
    });

    it.each(['capacity +', '(capacity + )', 'capacity + starts with requested'])('rejects a missing arithmetic term: %s', comparison => {
        const result = parse(`${prefix}\n        validate\n          require ${comparison}\n            message "Unavailable"\n`);
        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toEqual([DiagnosticCodes.ExpectedComparisonValue]);
    });

    it('does not treat subtraction as a clock offset unit in a property rule', () => {
        const result = parse(`${prefix}\n        validate\n          capacity >= now + requested - 1\n`);
        expect(result.diagnostics.map(diagnostic => diagnostic.code)).toContain(DiagnosticCodes.UnexpectedTokenInCondition);
    });
});
