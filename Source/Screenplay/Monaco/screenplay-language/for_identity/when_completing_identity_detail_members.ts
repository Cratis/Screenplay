// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { contextVariableEntries } from '../completion-items';
import { symbolsForBuffer } from '../symbols';

const lines = [
    'identity',
    '  profile Profile from query ProfileById by $identity.id',
    '  nickname String from claim "nickname"',
    'module M',
    '  feature F',
    '    slice StateView S',
    '      readmodel Profile',
    '        id Uuid',
    '        department String',
    '        tags String[]',
    '      query ProfileById => Profile optional',
    '        by id Uuid',
    '    slice StateView T',
    '      readmodel Profile',
    '        id Uuid',
    '        nickname String',
    '      query OtherProfileById => Profile optional',
    '        by id Uuid',
];

describe('when completing identity detail members', () => {
    const labels = contextVariableEntries(symbolsForBuffer(lines), lines, 0).map(entry => entry.label);

    it('should offer each single value member of the read model its query returns', () => {
        labels.filter(label => label.startsWith('$identity.profile.')).should.deep.equal(['$identity.profile.id', '$identity.profile.department']);
    });

    it('should not offer members of a claim sourced detail', () => {
        labels.filter(label => label.startsWith('$identity.nickname.')).should.deep.equal([]);
    });
});
