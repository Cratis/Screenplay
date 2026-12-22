// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, describe, it } from 'vitest';
import { parseProjectionSource } from '../../ScreenplayCompiler';

describe('when reading projection source with an unexpected root', () => {
    let result: ReturnType<typeof parseProjectionSource>;

    beforeEach(() => {
        result = parseProjectionSource('unexpected Root', 'unexpected.play');
    });

    it('should fail', () => result.success.should.equal(false));
    it('should return no roots', () => result.value.should.deep.equal([]));
    it('should name the unexpected header keyword', () => result.diagnostics.map(({ guidance: _guidance, ...diagnostic }) => diagnostic).should.deep.equal([{
        severity: 'error', code: 'PLAY0054', message: "Expected 'projection', got 'unexpected'",
        location: { line: 1, column: 1, path: 'unexpected.play' }, arguments: {},
    }]));
});
