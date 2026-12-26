// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { contextVariableEntries } from '../completion-items';
import { hoverContent } from '../hover-content';
import { symbolsForBuffer } from '../symbols';

const lines = [
    'type Address',
    '  city String',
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
    '        address Address',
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

    it('should describe a member only when it has a single value', () => {
        const hover = (member: string) => {
            const mapping = `          value = $identity.profile.${member}`;
            const end = mapping.length + 1;
            return hoverContent([mapping], 0, member, end - member.length, end, symbolsForBuffer(lines))!;
        };

        hover('department').should.contain('**$identity.profile.department**');
        hover('address').should.contain('**$identity.profile** ');
    });
});
