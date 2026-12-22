// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { completionEntriesFor } from '../completion-planner';
import { hoverContent } from '../hover-content';
import { validateLines } from '../validation';

const preset = 'platform standard';

describe('when authoring the platform preset', () => {
    it('should offer the preset only once at the root', () => {
        completionEntriesFor([]).filter(entry => entry.label === preset).map(entry => entry.insertText).should.deep.equal([preset]);
        completionEntriesFor([], { headers: [], document: [preset] }).map(entry => entry.label).should.not.contain(preset);
        completionEntriesFor(['module']).map(entry => entry.label).should.not.contain(preset);
    });

    it('should explain the token requirement and the reserved OAuth profile', () => {
        const docs = hoverContent([preset], 0, 'platform', 1, 9)!;
        docs.should.contain('tokens personal');
        docs.should.contain('standard-oauth');
        (hoverContent(['ui profile Browser', '  target platform web'], 1, 'platform', 10, 18) === docs).should.equal(false);
    });

    it.each([
        ['platform', 'PLAY1260'],
        [preset, 'PLAY1261'],
        ['platform standard-oauth', 'PLAY1262'],
    ])('should surface the compiler diagnostic for %s', (source, code) => {
        validateLines([source]).map(issue => issue.code).should.contain(code);
    });
});
