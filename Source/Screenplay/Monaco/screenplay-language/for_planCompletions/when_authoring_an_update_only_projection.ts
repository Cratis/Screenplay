// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';

it.each([
    { line: '        from PaymentRecorded key invoiceId ', scope: [], offered: true },
    { line: '        from PaymentRecorded ', scope: [], offered: false },
    { line: '        from PaymentRecorded key $eventSourceId ', scope: [], offered: false },
    { line: '          from PaymentRecorded key invoiceId ', scope: ['        children payments identified by invoiceId'], offered: false },
])('should offer update only only on a root from with an inline payload path: $line', ({ line, scope, offered }) => {
    const lines = ['module Billing', '  feature Receivables', '    slice StateView Balance', '      projection InvoiceBalance', ...scope, line];
    const plan = planCompletions(lines, lines.length - 1, line);
    expect(plan.kind === 'entries' && plan.entries.some(entry => entry.label === 'update only')).toEqual(offered);
});
