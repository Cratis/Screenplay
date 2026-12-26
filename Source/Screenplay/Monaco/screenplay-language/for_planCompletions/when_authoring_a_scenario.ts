// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';

describe('when authoring a scenario', () => {
    it.each([
        { body: ['    '], label: 'scenario' },
        { body: ['    scenario OrderToDelivery', '      '], label: 'step' },
        { body: ['    scenario OrderToDelivery', '      step Place', '        when '], label: 'append' },
    ])('should offer $label in its authoring context', ({ body, label }) => {
        const lines = ['module Orders', '  feature Delivery', ...body];
        const plan = planCompletions(lines, lines.length - 1, lines.at(-1)!);
        expect(plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : []).toContain(label);
    });
});
