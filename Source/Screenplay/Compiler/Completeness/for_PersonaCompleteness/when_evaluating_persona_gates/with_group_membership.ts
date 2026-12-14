// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { withGate } from './given/a_gated_command';

const gate = '  require group "corp:Finance"';

describe('when evaluating a persona gate requiring group membership', () => {
    it.each([
        ['group "corp:Finance" or role "Member"', ['PLAY0576']],
        ['claim "GROUPS" matches "corp:Finance"', []],
        ['claim "groups" matches "corp:finance"', ['PLAY0575']],
        ['claim "team" matches "corp:Finance"', ['PLAY0575']],
        ['role "Member" or group "corp:Finance"', ['PLAY0576', 'PLAY0575']],
    ] as const)('should report the outcome for %s', (personaCondition, codes) => {
        expect(withGate(gate, 'Required', personaCondition).map(diagnostic => diagnostic.code).sort()).toEqual([...codes].sort());
    });
});
