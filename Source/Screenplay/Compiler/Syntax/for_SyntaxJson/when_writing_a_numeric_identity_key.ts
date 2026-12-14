// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { toCompleteSyntaxJson } from '../SyntaxJson';

describe('when writing a numeric identity key', () => {
    it('should preserve a whole number beyond JavaScript integer precision', () => {
        const result = parse(`identity
  office Office optional from query MyOffice by 9007199254740993
module Projects
  feature Directory
    slice StateView FindOffice
      readmodel Office
        person Int
      query MyOffice => Office optional
        by person Int`);
        result.diagnostics.should.deep.equal([]);

        const wire = toCompleteSyntaxJson(result.value) as { identity: { details: { source: { by: { value: unknown } } }[] } };

        expect(wire.identity.details[0].source.by.value).toEqual({ literalType: 'ExactNumber', value: '9007199254740993' });
    });
});
