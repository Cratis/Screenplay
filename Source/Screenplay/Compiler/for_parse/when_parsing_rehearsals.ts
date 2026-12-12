// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse, parseForAuthoring } from '../ScreenplayCompiler';

const source = `audience Preview

rehearsal Staging
  description "Against partners' test systems"
  grants Preview
  suspends Payments/Settlement

secret PartnerKey

secret PartnerSandboxKey

system PartnerApi
  setting baseUrl = "https://api.partner.com"
  setting baseUrl in Staging = "https://sandbox.partner.com"
  setting apiKey from secret PartnerKey
  setting apiKey in Staging from secret PartnerSandboxKey

module Payments
  feature Settlement
    slice StateChange SettleInvoice
      event InvoiceSettled
        invoiceId Uuid
`;

describe('when parsing a rehearsal', () => {
    const result = parse(source);
    const rehearsal = result.value.rehearsals![0];

    it('should report nothing', () => expect(result.diagnostics).toEqual([]));
    it('should read the name and description', () => expect([rehearsal.name, rehearsal.description]).toEqual(['Staging', "Against partners' test systems"]));
    it('should read the audience it grants', () => expect(rehearsal.grants.map(grant => grant.audience)).toEqual(['Preview']));
    it('should read the part it suspends', () => expect(rehearsal.suspends.map(suspension => suspension.path)).toEqual(['Payments/Settlement']));
    it('should read the rehearsal of each setting', () => expect(result.value.systems![0].settings!.map(setting => setting.rehearsal ?? null)).toEqual([null, 'Staging', null, 'Staging']));
    it('should omit the rehearsal of a production setting', () => expect(Object.keys(result.value.systems![0].settings![0])).not.toContain('rehearsal'));
    it('should omit rehearsals from a model that declares none', () => expect(Object.keys(parse('audience A\n').value)).not.toContain('rehearsals'));
});

describe('when validating rehearsals', () => {
    const codes = (text: string) => parseForAuthoring(text, undefined, undefined, true).diagnostics.map(diagnostic => diagnostic.code);

    it('should refuse a malformed line', () => expect(codes('rehearsal Staging\n  grants\n  suspends Payments/\n  owner Someone\n')).toEqual(['PLAY1213', 'PLAY1213', 'PLAY1213']));
    it('should refuse an invalid name', () => expect(codes('rehearsal Load_Test\nrehearsal 2026\nrehearsal Load-Test-With-A-Name-Far-Longer-Than-Allowed\n')).toEqual(['PLAY1214', 'PLAY1214', 'PLAY1214']));
    it('should refuse production and main in any casing', () => expect(codes('rehearsal Production\nrehearsal main\n')).toEqual(['PLAY1215', 'PLAY1215']));
    it('should refuse a duplicate ignoring case', () => expect(codes('rehearsal Staging\nrehearsal staging\n')).toEqual(['PLAY1216']));
    it('should refuse an undeclared audience', () => expect(codes('rehearsal Staging\n  grants Preview\n')).toEqual(['PLAY1217']));
    it('should refuse a path that names no part', () => expect(codes('rehearsal Staging\n  suspends Payments\n')).toEqual(['PLAY1218']));
    it('should resolve a module, a feature, a nested feature and a slice', () => expect(codes(`rehearsal Staging
  suspends Billing
  suspends Billing/Invoicing
  suspends Billing/Invoicing/Reminders
  suspends Billing/Invoicing/Reminders/SendReminder

module Billing
  feature Invoicing
    slice StateChange SendInvoice
      event InvoiceSent
        invoiceId Uuid
    feature Reminders
      slice StateChange SendReminder
        event ReminderSent
          invoiceId Uuid
`)).toEqual([]));
    it('should refuse a setting in an undeclared rehearsal', () => expect(codes('system S\n  setting k in Staging = 1\n')).toEqual(['PLAY1219']));
    it('should match the rehearsal of a setting ignoring case', () => expect(codes('rehearsal Staging\nsystem S\n  setting k in staging = 1\n')).toEqual([]));
    it('should refuse a duplicate mapping in one rehearsal', () => expect(codes('rehearsal Staging\nsystem S\n  setting k in Staging = 1\n  setting k in staging = 2\n')).toEqual(['PLAY0994']));
    it('should accept the same setting for production and a rehearsal', () => expect(codes('rehearsal Staging\nsystem S\n  setting k = 1\n  setting k in Staging = 2\n')).toEqual([]));
});
