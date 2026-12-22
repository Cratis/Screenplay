// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../../Files/PlayApplicationAssembly';
import { compile } from '../../ScreenplayCompiler';

const filtered = (literal: string) => `module Booking
  feature Slots
    slice StateView Openings
      event SlotOpened
        id Uuid
        opens Time
      query Late => Slot[]
        where "Late slots"
          opens >= "${literal}"
      projection Slot
        from SlotOpened key id
          opens = opens
`;

const declared = 'module Booking\n  feature Slots\n    slice StateChange Open\n      event SlotOpened\n        opens Time\n';

describe('when compiling time of day values', () => {
    for (const literal of ['00:00', '23:59:59', '23:59:59.9999999']) {
        it(`should accept '${literal}'`, () => {
            compile(filtered(literal)).diagnostics.should.be.empty;
        });
    }

    for (const literal of ['24:00', '9:00', '09:60', '09:00:00.12345678', '09:00Z', '09:00\n', 'noon']) {
        it(`should refuse '${JSON.stringify(literal)}'`, () => {
            const source = filtered(JSON.stringify(literal).slice(1, -1));
            compile(source).diagnostics.map(diagnostic => diagnostic.code).should.deep.equal([DiagnosticCodes.InvalidQueryRowFilter]);
        });
    }

    it('should refuse a concept over Time when another file declares Time', () => {
        const result = compileApplication(new Map([
            ['application.play', 'concept Shift : Time\nimport "types.play"'],
            ['types.play', 'concept Time : String'],
        ]), ['application.play']);
        result.diagnostics.map(diagnostic => [diagnostic.code, diagnostic.location.line, diagnostic.location.column, diagnostic.message]).should.deep.equal([
            [DiagnosticCodes.UnknownPrimitiveType, 1, 1, "Unknown primitive type 'Time' - this application declares 'Time' itself; expected Uuid, String, Int, Decimal, Bool, Date, DateTime or Enum"],
        ]);
    });

    it('should keep an imported Time unresolved rather than a primitive', () => {
        const result = compile(`import Contracts.Time\nconcept Shift : Time\n${declared}`);
        result.diagnostics.map(diagnostic => diagnostic.code).should.include(DiagnosticCodes.UnknownPrimitiveType);
    });
});
