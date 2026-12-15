// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';

const document = (action: string, continuation = '') => `numbers exact
behavior OpenInvoice
  on click
    ${action}
      with invoiceId from item.invoiceId
${continuation}`;

describe('when opening a screen as a dialog from an interaction', () => {
    it.each([
        ['open dialog screen InvoiceDetails', 'OpenScreenDialogActionSyntax', 'screen', 'InvoiceDetails'],
        ['open dialog screen', 'OpenDialogActionSyntax', 'dialogTemplate', 'screen'],
    ])('should retain %s and its arguments', (action, kind, member, value) => {
        const [parsed] = parse(document(action)).value.behaviors![0].bindings[0].actions;
        const target = member === 'screen' && 'screen' in parsed ? parsed.screen : 'dialogTemplate' in parsed ? parsed.dialogTemplate : undefined;
        [parsed.kind, target, parsed.arguments[0].name, parsed.arguments[0].binding].should.deep.equal([kind, value, 'invoiceId', 'item.invoiceId']);
    });

    it.each([
        ['result', 'PLAY1246'], ['success', 'PLAY0320'], ['failure', 'PLAY0320'],
    ])('should refuse on %s', (keyword, code) => {
        parse(document('open dialog screen InvoiceDetails', `      on ${keyword}\n        close dialog\n`)).diagnostics.map(diagnostic => diagnostic.code).should.include(code);
    });
});
