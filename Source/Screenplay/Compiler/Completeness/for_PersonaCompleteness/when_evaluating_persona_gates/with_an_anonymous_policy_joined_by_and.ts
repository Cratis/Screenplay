// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { withGate } from './given/a_gated_command';

describe('when evaluating a gate joining an anonymous policy with and', () => {
    const codes = (role: string) => withGate(`  require anonymous\npolicy Other\n  require role "${role}"`, 'Required and Other').map(diagnostic => diagnostic.code);

    it('should report nothing when the other policy admits the persona', () => codes('A').should.deep.equal([]));
    it('should report the denial when the other policy refuses the persona', () => codes('B').should.deep.equal(['PLAY0575']));
});
