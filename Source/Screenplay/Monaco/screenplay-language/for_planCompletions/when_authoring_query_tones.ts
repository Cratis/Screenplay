// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { planCompletions } from '../completion-planner';

const slice = ['module Billing', '  feature Invoices', '    slice StateView Invoices'];
const toneLabels = ['tone', 'danger', 'warning', 'success', 'otherwise'];

describe('when authoring query tones', () => {
    it.each([
        { context: 'in a query', lines: ['      query List => Invoice[]', '        '], expected: ['tone'] },
        { context: 'in a tone block', lines: ['      query List => Invoice[]', '        tone dueState', '          '], expected: ['danger', 'warning', 'success', 'otherwise'] },
        { context: 'in a table', lines: ['      screen Invoices', '        table Invoice', '          '], expected: [] }
    ])('should offer the query tone forms available $context', ({ lines, expected }) => {
        const document = [...slice, ...lines];
        const plan = planCompletions(document, document.length - 1, document.at(-1)!);
        const labels = plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : [];
        labels.filter(label => toneLabels.includes(label)).should.have.members(expected);
    });
});
