// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse, parseForAuthoring } from '../../ScreenplayCompiler';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';

const source = (...scenario: string[]) => [
    'module Orders',
    '  feature Delivery',
    '    scenario Ship',
    ...scenario.map(line => `      ${line}`),
    '    slice StateChange Place',
    '      command PlaceOrder',
    '        orderId String identifier',
    '        produces OrderPlaced',
    '          for orderId',
    '          orderId = orderId',
    '      event OrderPlaced',
    '        orderId String',
].join('\n');

const act = ['step Start', '  when PlaceOrder orderId = "order-1"'];
const reported = (...scenario: string[]) => parse(source(...scenario)).diagnostics
    .filter(diagnostic => diagnostic.severity === 'error')
    .map(({ code, message }) => ({ code, message }));

describe('when checking what a scenario refers to', () => {
    it('should accept declared commands, events and properties', () =>
        expect(reported('given OrderPlaced orderId = "order-0"', ...act, '  then OrderPlaced orderId = "order-1"')).toEqual([]));

    it.each([
        ['command', ['step Start', '  when Missing'], "Specification command 'Missing' is unresolved."],
        ['command property', ['step Start', '  when PlaceOrder missing = "x"'], "The command property 'missing' is unresolved."],
        ['shared event', ['given Missing', ...act], "Specification event 'Missing' is unresolved."],
        ['appended event', ['step Start', '  when append Missing'], "Specification event 'Missing' is unresolved."],
        ['expected event', [...act, '  then Missing'], "Specification event 'Missing' is unresolved."],
        ['event property', [...act, '  then OrderPlaced missing = "x"'], "The event property 'missing' is unresolved."],
        ['shared read model', ['given readmodel Missing', ...act], "Specification read model 'Missing' is unresolved."],
        ['expected read model', [...act, '  then readmodel Missing'], "Specification read model 'Missing' is unresolved."],
        ['absent read model', [...act, '  then no readmodel Missing for "order-1"'], "Specification read model 'Missing' is unresolved."],
        ['expected query', [...act, '  then query Missing'], "Specification query 'Missing' is unresolved."],
    ])('should report an undeclared %s', (_, scenario, message) =>
        expect(reported(...scenario)).toContainEqual({ code: DiagnosticCodes.InvalidSemanticBinding, message }));

    it('should accept a declared query', () => {
        const model = [
            source(...act, '  then query AllOrders'),
            '    slice StateView Orders',
            '      readmodel Order',
            '        orderId String',
            '      projection Order => Order',
            '        from OrderPlaced',
            '          key orderId',
            '      query AllOrders => Order[]',
        ].join('\n');
        expect(parse(model).diagnostics.filter(({ message }) => message.startsWith('Specification query'))).toEqual([]);
    });

    it('should leave undeclared references to assembly when the file imports others', () =>
        expect(parseForAuthoring(`import "other.play"\n${source('step Start', '  when Missing', '  then query Missing')}`).diagnostics
            .filter(({ code }) => code === DiagnosticCodes.InvalidSemanticBinding)).toEqual([]));

    it('should report a step caller with an undeclared persona', () =>
        expect(reported('step Start', '  given caller as Stranger', '  when PlaceOrder orderId = "order-1"').map(({ code }) => code))
            .toContain(DiagnosticCodes.InvalidSpecificationCallerPersona));
});
