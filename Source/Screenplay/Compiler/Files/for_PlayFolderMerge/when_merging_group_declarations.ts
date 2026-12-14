// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parseFolder } from '../PlayApplicationAssembly';

const policy = { path: 'policy.play', source: 'policy Finance\n  require group "Finance"' };
const declaration = { path: 'groups.play', source: 'group Finance' };

describe('when merging group declarations across files', () => {
    it('should let a policy use a group declared in another file', () => expect(parseFolder([policy, declaration]).diagnostics).toEqual([]));
    it('should report a duplicate in a second declaration file', () => expect(parseFolder([policy, declaration, { ...declaration, path: 'other.play' }])
        .diagnostics.map(diagnostic => [diagnostic.code, diagnostic.location.path])).toEqual([['PLAY1235', 'other.play']]));
});
