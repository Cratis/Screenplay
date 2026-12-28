// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { exampleValueFor } from '../example-values';
import { scanDocument } from '../symbols';
import { validateLines } from '../validation';

const unknownPrimitive = (lines: string[]) => validateLines(lines).filter(issue => issue.code === 'PLAY0008');

describe('when authoring time values', () => {
    it('should accept a concept over Time', () => unknownPrimitive(['concept OpeningTime : Time']).should.be.empty);
    it('should refuse a concept over a declared Time', () => unknownPrimitive(['concept Time : String', 'concept Shift : Time']).length.should.equal(1));
    it('should give a time of day as the example', () => exampleValueFor('Time', scanDocument([])).should.equal('"09:00:00"'));
    it('should follow the declared Time in the example', () => exampleValueFor('Time', scanDocument(['concept Time : Int'])).should.equal('1'));
});
