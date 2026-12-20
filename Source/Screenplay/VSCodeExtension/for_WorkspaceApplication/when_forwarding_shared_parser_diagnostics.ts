// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import vectors from '../../Compiler/Conformance/diagnostics.json';
import { WorkspaceApplication } from '../WorkspaceApplication';

const sharedCodes = new Set(['PLAY0514', 'PLAY0515', 'PLAY0518', 'PLAY0519', 'PLAY0341', 'PLAY0342', 'PLAY0343', 'PLAY0344', 'PLAY0391', 'PLAY0453', 'PLAY0478']);
for (const code of ['PLAY0300', 'PLAY0301', 'PLAY0302', 'PLAY0303', 'PLAY0304', 'PLAY0305', 'PLAY0306', 'PLAY0308', 'PLAY0309', 'PLAY0310', 'PLAY0311', 'PLAY0312', 'PLAY0313', 'PLAY0314', 'PLAY0315', 'PLAY0316', 'PLAY0317', 'PLAY0318', 'PLAY0321', 'PLAY0323', 'PLAY0325', 'PLAY0326']) sharedCodes.add(code);
const cases = (vectors as { cases: { name: string; source: string[]; diagnostics: string[]; files?: unknown }[] }).cases.filter(vector => vector.diagnostics.some(diagnostic => sharedCodes.has(diagnostic.split('@')[0])));

describe('when forwarding shared workspace parser diagnostics', () => {
    it.each(cases)('should preserve the shared diagnostics in $name', vector => {
        const workspace = new WorkspaceApplication();
        workspace.set('application.play', vector.source.join('\n'));
        const expected = vector.diagnostics.filter(diagnostic => sharedCodes.has(diagnostic.split('@')[0]));
        workspace.diagnosticsFor('application.play').filter(diagnostic => sharedCodes.has(diagnostic.code))
            .map(diagnostic => `${diagnostic.code}@${diagnostic.location.line}`).should.deep.equal(expected);
    });
});
