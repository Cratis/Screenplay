// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';

const document = (target: string) => `module Billing
  feature Invoices
    slice StateView Browse
      screen InvoiceList
        toolbar invoiceActions
          item details ${target}
            parameter invoiceId from item.invoiceId
`;

describe('when opening a screen as a dialog from a toolbar', () => {
    it.each([
        ['dialog screen InvoiceDetails', 'InvoiceDetails', 'ScreenDialog'],
        ['dialog   screen  InvoiceDetails', 'InvoiceDetails', 'ScreenDialog'],
        ['dialog screen', 'screen', 'Dialog'],
    ])('should retain %s and its binding', (target, name, kind) => {
        const parsed = parse(document(target)).value;
        const toolbar = parsed.modules[0].features[0].slices[0].screens![0].directives[0];
        if (toolbar.kind !== 'ScreenToolbarSyntax') throw new Error('Missing toolbar');
        const [item] = toolbar.items;
        [item.syntaxKind, item.target, item.parameters[0].name].should.deep.equal([kind, name, 'invoiceId']);
    });
});
