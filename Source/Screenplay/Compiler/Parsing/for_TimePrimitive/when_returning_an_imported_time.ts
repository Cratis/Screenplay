// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parse } from '../../ScreenplayCompiler';

const specification = (property: string, response: string, expectation: string) => `type Payload
  opensAt Time
module Booking
  feature Slots
    slice StateChange Open
      command Open
        ${property}
        ${response}
      specification Accepts
        when Open
        ${expectation}
`;

const returnErrors = (source: string) => parse(source).diagnostics.filter(diagnostic => diagnostic.code === DiagnosticCodes.InvalidReturnExpectation);

describe('when returning an imported time', () => {
    for (const [property, response, expectation] of [
        ['value Time', 'returns value', 'then returns "opaque"'],
        ['value Time', 'returns\n          result = value', 'then returns\n          result = "opaque"'],
        ['value Payload', 'returns value', 'then returns value\n          opensAt = "opaque"'],
    ]) {
        const source = specification(property, response, expectation);
        it(`should leave '${expectation.replace(/\s+/g, ' ')}' unresolved`, () => {
            returnErrors(`import External.Time\n${source}`).should.be.empty;
        });
        it(`should refuse '${expectation.replace(/\s+/g, ' ')}' for the primitive`, () => {
            returnErrors(source).should.not.be.empty;
        });
    }
});
