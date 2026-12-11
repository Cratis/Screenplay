// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '@cratis/screenplay-compiler';
import { validateLines } from '../validation';

const issues = (condition: string) => validateLines([
    'module Inventory', '  feature Reservations', '    slice StateChange Reserve', '      command Reserve',
    '        capacity Int', '        requested Int', '        validate', `          require ${condition}`,
    '            message "Unavailable"',
]).filter(issue => issue.code === DiagnosticCodes.ExpectedComparisonOperator);

describe('when authoring a command requirement with condition arithmetic', () => {
    it('accepts an arithmetic subject', () => expect(issues('capacity - requested >= 0')).toEqual([]));
    it('flags arithmetic on the right at the requirement', () => expect(issues('requested <= capacity - 1').map(issue => issue.line)).toEqual([7]));
});
