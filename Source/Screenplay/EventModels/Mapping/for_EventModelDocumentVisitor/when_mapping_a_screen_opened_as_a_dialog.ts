// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { toEventModelDocument } from '../EventModelDocumentVisitor';

const document = (opening: string) => `module Billing
  feature Invoices
    slice StateView Browse
      readmodel Invoice
        invoiceId Uuid
      query ListInvoices => Invoice[]
      screen InvoiceList
        title "Invoices"
        data Invoice[] via query ListInvoices
${opening}
      screen InvoiceDetails
        title "Invoice"
`;

describe('when mapping a screen opened as a dialog', () => {
    it('should leave the event model board unchanged', () => {
        const withDialog = parse(document('        on click\n          open dialog screen InvoiceDetails'));
        const withoutDialog = parse(document(''));
        withDialog.diagnostics.should.deep.equal(withoutDialog.diagnostics);
        toEventModelDocument(withDialog.value, 'Billing').should.deep.equal(toEventModelDocument(withoutDialog.value, 'Billing'));
    });
});
