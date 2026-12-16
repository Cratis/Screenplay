// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { planCompletions } from '../completion-planner';
import { hoverContent } from '../hover-content';
import { scanDocument } from '../symbols';

const screen = ['module Billing', '  feature Invoices', '    slice StateView Browse', '      screen InvoiceDetails', '      screen InvoiceList'];

function labels(lines: string[]): string[] {
    const document = [...screen, ...lines];
    const plan = planCompletions(document, document.length - 1, document.at(-1)!);
    return plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : plan.kind === 'screens' ? scanDocument(document).screens.map(item => item.name) : [];
}

describe('when authoring screen dialogs', () => {
    it.each([
        { lines: ['        on click', '          open dialog '], label: 'screen' },
        { lines: ['        toolbar invoiceActions', '          item details dialog '], label: 'screen' },
        { lines: ['        on click', '          open dialog screen '], label: 'InvoiceDetails' },
        { lines: ['        toolbar invoiceActions', '          item details dialog screen '], label: 'InvoiceDetails' },
        { lines: ['        on click', '          open dialog screen InvoiceDetails', '            '], label: 'with' },
    ])('should suggest $label', ({ lines, label }) => {
        labels(lines).should.include(label);
    });

    it('should describe opening over the current screen', () => {
        const line = '          open dialog screen InvoiceDetails';
        const start = line.indexOf('screen') + 1;
        const lineHover = hoverContent([...screen, '        on click', line], screen.length + 1, 'screen', start, start + 'screen'.length);
        [lineHover !== null, lineHover !== hoverContent(screen, screen.length - 1, 'screen', 7, 13)].should.deep.equal([true, true]);
    });
});
