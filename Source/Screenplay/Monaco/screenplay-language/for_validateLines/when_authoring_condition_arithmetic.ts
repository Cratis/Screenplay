// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '@cratis/screenplay-compiler';
import { validateLines } from '../validation';

const issues = (condition: string) => validateLines([
    'module Inventory', '  feature Reservations', '    slice StateChange Reserve', '      command Reserve',
    '        capacity Int', '        requested Int', '        validate', `          require ${condition}`,
    '            message "Unavailable"',
]);

describe('when authoring a command requirement with condition arithmetic', () => {
    it('accepts an arithmetic subject', () => expect(issues('capacity - requested >= 0')).toEqual([]));
    it.each([
        ['requested <= capacity - 1', DiagnosticCodes.ExpectedComparisonOperator, 'error'],
        ['capacity + missing <= 10', DiagnosticCodes.UnknownRequirementOperand, 'warning'],
        ['capacity + requested <= stock.reserved', DiagnosticCodes.UnknownRequirementOperandSource, 'warning'],
    ])('flags %s at the requirement', (condition, code, severity) => {
        expect(issues(condition)).toContainEqual(expect.objectContaining({ line: 7, code, severity }));
    });
});
