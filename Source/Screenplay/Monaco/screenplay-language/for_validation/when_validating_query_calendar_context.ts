// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { diagnosticCodes } from '../diagnostic-codes';
import { validateLines } from '../validation';

const source = (member: string) => [
    'context',
    '  readerZone time zone',
    'module Work',
    '  feature Tasks',
    '    slice StateView Browse',
    '      readmodel Task',
    '        dueOn Date',
    '      query Overdue => Task[]',
    `        calendar from $context.${member}`,
    '        filter dueOn < today',
];

describe('when validating query calendar context', () => {
    it.each([
        { member: 'readerZone', expected: [] },
        { member: 'timeZone', expected: [] },
        { member: 'readerZone.extra', expected: [8] },
        { member: 'occurred', expected: [8] },
    ])('should resolve $member only against trusted zone members', ({ member, expected }) => {
        validateLines(source(member)).filter(issue => issue.code === diagnosticCodes.unknownContextPath)
            .map(issue => issue.line).should.deep.equal(expected);
    });
});
