// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect } from 'vitest';

// One module, one feature, a state change and a state view, each carrying prose. Some constructs have a description,
// some only documentation and some both; one query has a description the board does not draw.
export const authoredProseSource = [
    'system Mailer',
    '  description "Sends mail"',
    'module Billing',
    '  description "Owns invoice decisions"',
    '  documentation',
    '    ```markdown',
    '    Billing boundary notes',
    '    ```',
    '  feature Invoices',
    '    documentation',
    '      ```markdown',
    '      Invoices are drafted before issue',
    '      ```',
    '    slice StateChange IssueInvoice',
    '      description "Issue one invoice"',
    '      operation ArchiveInvoice',
    '        description "Archive the issued invoice"',
    '        uses Mailer',
    '      command IssueInvoice',
    '        documentation',
    '          ```markdown',
    '          Delivery is decided elsewhere',
    '          ```',
    '        number String',
    '        produces InvoiceIssued',
    '          number = number',
    '        produces ArchiveInvoice',
    '      event InvoiceIssued',
    '        description "An invoice was issued"',
    '        number String',
    '      specification IssuingAnInvoice',
    '        description "Witnesses issuance"',
    '        when IssueInvoice',
    '          number = "42"',
    '        then InvoiceIssued',
    '          number = "42"',
    '    slice Automation NotifyFinance',
    '      operation NotifyFinance',
    '        description "Tell finance an invoice went out"',
    '        uses Mailer',
    '      reaction FinanceNotifier',
    '        when InvoiceIssued',
    '          invokes NotifyFinance',
    '    slice StateView InvoiceStatus',
    '      readmodel InvoiceStatus',
    '        description "Whether issuance happened"',
    '        documentation',
    '          ```markdown',
    '          Delivery is not tracked here',
    '          ```',
    '        number String',
    '      query InvoiceByNumber => InvoiceStatus?',
    '        description "One invoice by number"',
    '        by number String',
    'module Reporting',
    '  documentation',
    '    ```markdown',
    '    Reporting is documented only',
    '    ```',
    '  feature Summaries',
    '    slice StateView InvoiceTotals',
    '      readmodel InvoiceTotals',
    '        total Number',
].join('\n');

// What the real board shows: the description, or the documentation when there is none, in the visible description
// of each card and of the module, feature, slice and specification headers. The documentation of an element that
// has both is only in its tooltip.
export function expectAuthoredProseVisible(board: Element): void {
    const visible = [...board.querySelectorAll('.event-model-description')].map(element => element.textContent!.trim());
    for (const text of [
        'Owns invoice decisions', 'Invoices are drafted before issue', 'Reporting is documented only',
        'Issue one invoice', 'Delivery is decided elsewhere', 'An invoice was issued', 'Witnesses issuance', 'Whether issuance happened',
    ]) {
        expect(visible).toContain(text);
    }
    expect(visible).not.toContain('Billing boundary notes');
    expect(visible).not.toContain('Delivery is not tracked here');
    // Pins the board's current gap: it reads query descriptions but draws none. Delete when the board renders queries.
    expect(board.textContent).not.toContain('One invoice by number');
    const titledElements = [...board.querySelectorAll<HTMLElement>('[title]')];
    for (const [signature, description] of [
        ['NotifyFinance()', 'Tell finance an invoice went out'],
        ['ArchiveInvoice()', 'Archive the issued invoice'],
    ]) {
        expect(titledElements.filter(element => element.title.includes(description) &&
            element.textContent?.includes(signature) && element.textContent.includes('Mailer'))).toHaveLength(1);
    }
}
