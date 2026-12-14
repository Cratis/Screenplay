// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { planCompletions } from '../completion-planner';

const slice = ['module Directory', '  feature People', '    slice StateView Profiles'];

function labels(lines: string[]): string[] {
    const document = [...slice, ...lines];
    const plan = planCompletions(document, document.length - 1, document.at(-1)!);
    return plan.kind === 'entries' ? plan.entries.map(entry => entry.label) : [];
}

describe('when authoring caller-sourced query keys', () => {
    it.each([
        { lines: ['      query OwnProfile => Profile optional', '        by reader String '], expected: 'from caller' },
        { lines: ['      query OwnProfile => Profile optional', '        by reader String from $identity.'], expected: '$identity.userName' },
        { lines: ['      query OwnProfile => Profile optional', '        by', '          reader String from $id'], expected: '$identity.id' },
        { lines: ['      specification OwnProfile', '        given caller', '          '], expected: 'userName' }
    ])('should suggest $expected', ({ lines, expected }) => {
        labels(lines).should.include(expected);
    });

    it('should not suggest a caller key for a graph query', () => {
        labels(['      query Roles => Role[] graph Access', '        by reader String ']).should.not.include('from caller');
    });
});
