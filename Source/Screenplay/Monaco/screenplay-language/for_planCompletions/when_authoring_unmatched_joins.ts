// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';
import { hoverContent } from '../hover-content';
import { validateLines } from '../validation';

const projection = ['module Billing', '  feature Activity', '    slice StateView Audit', '      projection Audit'];
const directive = 'include unmatched joins';

describe('when authoring unmatched joins', () => {
    it.each([
        { scope: ['        all'], line: '          include unm', offered: true },
        { scope: ['        every'], line: '          include unm', offered: false },
        { scope: ['        children entries identified by id', '          all'], line: '            include unm', offered: false },
    ])('should offer the directive only in a root all block: $scope', ({ scope, line, offered }) => {
        const lines = [...projection, ...scope, line];
        const plan = planCompletions(lines, lines.length - 1, line);
        expect(plan.kind === 'entries' && plan.entries.some(entry => entry.label === directive)).toEqual(offered);
    });

    it('should describe the directive on hover', () => {
        const lines = [...projection, '        all', `          ${directive}`];
        expect(hoverContent(lines, lines.length - 1, 'unmatched', 19, 28)).toContain(directive);
    });

    it('should report a repeated directive', () => {
        const lines = [...projection, '        all', `          ${directive}`, `          ${directive}`];
        expect(validateLines(lines).filter(issue => issue.code === 'PLAY1263')).toHaveLength(1);
    });
});
