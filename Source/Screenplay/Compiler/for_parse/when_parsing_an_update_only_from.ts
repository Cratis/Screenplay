// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse, parseProjectionSource } from '../ScreenplayCompiler';
import { toCompleteSyntaxJson, toSyntaxJson } from '../Syntax/SyntaxJson';

const root = 'projection InvoiceBalance\n';
const header = '  from PaymentRecorded key invoiceId';
const mapping = '\n    paid = amount\n';

describe('when parsing an update-only from handler', () => {
    it('should preserve the flag in syntax JSON', () => {
        const result = parseProjectionSource(root + header + ' update only' + mapping);
        expect(result.diagnostics).toEqual([]);
        expect(result.success).toBe(true);
        expect(toSyntaxJson(result.value[0].blocks[0])).toHaveProperty('updateOnly', true);
        expect(toCompleteSyntaxJson(result.value[0].blocks[0])).toMatchObject({
            updateOnly: true,
            events: [{ key: { kind: 'PathExpressionSyntax', path: 'invoiceId' } }],
        });
    });

    it('should omit the flag from an ordinary handler', () => {
        const result = parseProjectionSource(root + header + mapping);
        expect(result.diagnostics).toEqual([]);
        expect(toSyntaxJson(result.value[0].blocks[0])).not.toHaveProperty('updateOnly');
    });

    it.each([
        '  from PaymentRecorded, PaymentReversed key invoiceId update only\n    paid = amount',
        '  from PaymentRecorded update only\n    paid = amount',
        header + ' update only\n    key invoiceId\n    paid = amount',
        header + ' update only\n    parent $eventSourceId\n    paid = amount',
        '  from PaymentRecorded key $eventSourceId update only\n    paid = amount',
        '  from PaymentRecorded key $eventContext.eventSourceId update only\n    paid = amount',
        '  from PaymentRecorded key $causedBy update only\n    paid = amount',
    ])('should require one event with an inline payload key: %s', body => {
        expect(parseProjectionSource(root + body).diagnostics.map(diagnostic => diagnostic.code)).toEqual(['PLAY1238']);
    });

    it('should refuse the same event in both a plain and an update-only handler', () => {
        const source = root + header + ' update only' + mapping + header + mapping;
        expect(parseProjectionSource(source).diagnostics.map(diagnostic => diagnostic.code)).toEqual(['PLAY0801']);
    });

    it.each(['children payments identified by invoiceId', 'nested balance'])('should refuse the handler inside %s', scope => {
        const source = `${root}  ${scope}\n  ${header} update only\n      paid = amount`;
        expect(parseProjectionSource(source).diagnostics.map(diagnostic => diagnostic.code)).toEqual(['PLAY1239']);
    });
});

it.each([['InvoiceBalance', true], ['Missing', false]])('should refuse update-only composite keys on %s', (view, composite) => {
    const result = parse([
        'module Billing',
        '  feature Receivables',
        '    slice StateView Balance',
        '      event PaymentRecorded',
        '        invoiceId String',
        '        amount Decimal',
        '      readmodel InvoiceBalance',
        '        invoiceId String key',
        '        customerId String key',
        '        paid Decimal',
        `      projection Balance => ${view}`,
        '        from PaymentRecorded key invoiceId update only',
        '          paid = amount',
    ].join('\n'));
    expect(result.diagnostics.some(diagnostic => diagnostic.code === 'PLAY1238')).toBe(composite);
});
