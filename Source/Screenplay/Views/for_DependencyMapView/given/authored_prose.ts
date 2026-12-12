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
// of each card and of the slice and specification headers. The documentation of an element that has both is only in
// its tooltip. The module and feature headers draw their prose only when they have a description.
export function expectAuthoredProseVisible(board: Element): void {
    const visible = [...board.querySelectorAll('.event-model-description')].map(element => element.textContent!.trim());
    for (const text of ['Owns invoice decisions', 'Issue one invoice', 'Delivery is decided elsewhere', 'An invoice was issued', 'Witnesses issuance', 'Whether issuance happened']) {
        expect(visible).toContain(text);
    }
    expect(visible).not.toContain('Billing boundary notes');
    expect(visible).not.toContain('Delivery is not tracked here');
    // Pins the board's current gap: a header with only documentation draws nothing. Delete when the board draws it.
    // The headers are on the board, so the absence below is the board's choice and not a missing element.
    expect(board.textContent).toContain('Reporting');
    expect(board.textContent).toContain('Summaries');
    expect(visible).not.toContain('Invoices are drafted before issue');
    expect(visible).not.toContain('Reporting is documented only');
    expect(board.textContent).not.toContain('Invoices are drafted before issue');
    expect(board.textContent).not.toContain('Reporting is documented only');
    // Pins the board's current gap: it reads query descriptions but draws none. Delete when the board renders queries.
    expect(board.textContent).not.toContain('One invoice by number');
    const operations = [...board.querySelectorAll('.system-operations__operation')];
    expect(operations.filter(operation => operation.getAttribute('title')?.includes('Tell finance an invoice went out') && operation.textContent!.includes('Mailer'))).toHaveLength(1);
    // Pins the board's current gap: it draws operations only in an automation's system row. Delete when the board draws them for other slices.
    expect(board.textContent).not.toContain('Archive the issued invoice');
    expect(operations.map(operation => operation.getAttribute('title') ?? '').filter(title => title.includes('Archive the issued invoice'))).toEqual([]);
}
