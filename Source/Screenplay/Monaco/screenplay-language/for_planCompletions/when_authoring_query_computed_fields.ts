// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '@cratis/screenplay-compiler';
import { planCompletions } from '../completion-planner';
import { validateLines } from '../validation';

const source = (line: string) => [
    'concept DueDate : Date',
    'module Billing',
    '  feature Invoices',
    '    slice StateView Browse',
    '      readmodel Invoice',
    '        due DueDate optional',
    '        issued Date',
    '        timestamps Date[]',
    '        recorded DateTime',
    '      query List => Invoice[]',
    '        calendar "Europe/Oslo"',
    `        ${line}`,
];

describe('when authoring query computed fields', () => {
    it('should offer a computed field declaration in a declarative query', () => {
        const document = source('');
        const plan = planCompletions(document, document.length - 1, document.at(-1)!);
        (plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : []).should.include('compute');
    });

    it.each([
        ['compute daysLate = days from ', ['due', 'issued', 'today']],
        ['compute daysLate = days from today to ', ['due', 'issued']],
        ['compute daysLate = days from due to to', ['today']],
    ] as const)('should offer only admissible date operands after %s', (line, expected) => {
        const document = source(line);
        const plan = planCompletions(document, document.length - 1, document.at(-1)!);
        (plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : []).should.have.members(expected);
    });

    it('should report a non-Date operand at the declaration', () => {
        validateLines(source('compute daysLate = days from recorded to today'))
            .filter(issue => issue.code === DiagnosticCodes.InvalidQueryComputedField).map(issue => issue.line).should.deep.equal([11]);
    });
});
