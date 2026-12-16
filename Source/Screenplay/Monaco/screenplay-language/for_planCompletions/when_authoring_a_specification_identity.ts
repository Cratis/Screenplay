// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { planCompletions } from '../completion-planner';

function labels(...body: string[]): string[] {
    const lines = ['module Billing', '  feature Invoices', '    slice StateChange Register', '      specification Registers', ...body];
    const plan = planCompletions(lines, lines.length - 1, lines.at(-1)!);
    return plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : [];
}

describe('when authoring a specification identity', () => {
    it.each([
        { line: '        ', expected: 'given identity' },
        { line: '        given ', expected: 'identity' },
    ])('should suggest $expected at a specification step', ({ line, expected }) => {
        labels(line).should.include(expected);
    });

    it('should offer audit fields only in the audit fixture', () => {
        labels('        given identity', '          ').should.have.members(['subject', 'name', 'userName']);
        labels('        given caller', '          ').should.not.include('subject');
    });
});
