// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import vectors from '../../Compiler/Conformance/diagnostics.json';
import { WorkspaceApplication } from '../WorkspaceApplication';

const sharedCodes = new Set([
    'PLAY0151', 'PLAY0351', 'PLAY0661', 'PLAY0662',
    'PLAY0514', 'PLAY0515', 'PLAY0518', 'PLAY0519', 'PLAY0341', 'PLAY0342', 'PLAY0343', 'PLAY0344', 'PLAY0391', 'PLAY0453', 'PLAY0478', 'PLAY0666',
    'PLAY0195', 'PLAY0245', 'PLAY0247', 'PLAY0248', 'PLAY0251', 'PLAY0252', 'PLAY0290', 'PLAY0326', 'PLAY0442', 'PLAY0443', 'PLAY0444', 'PLAY0450', 'PLAY0465', 'PLAY0468', 'PLAY0888', 'PLAY0889', 'PLAY0942', 'PLAY0943',
    'PLAY0300', 'PLAY0301', 'PLAY0302', 'PLAY0303', 'PLAY0304', 'PLAY0305', 'PLAY0306', 'PLAY0308', 'PLAY0309', 'PLAY0310', 'PLAY0311', 'PLAY0312',
    'PLAY0313', 'PLAY0314', 'PLAY0315', 'PLAY0316', 'PLAY0317', 'PLAY0318', 'PLAY0321', 'PLAY0323', 'PLAY0325',
    'PLAY0330', 'PLAY0331', 'PLAY0332', 'PLAY0333', 'PLAY0334', 'PLAY0335', 'PLAY0336', 'PLAY0337', 'PLAY0338', 'PLAY0339',
    'PLAY1151', 'PLAY1152', 'PLAY1153', 'PLAY1154', 'PLAY1155', 'PLAY1156', 'PLAY1157', 'PLAY1158', 'PLAY1159', 'PLAY1160', 'PLAY1161',
    'PLAY1162', 'PLAY1163', 'PLAY1164', 'PLAY1242', 'PLAY1243', 'PLAY1244', 'PLAY1245', 'PLAY1276', 'PLAY1289',
]);
// The standalone workspace does not register host triggers.
const cases = (vectors as { cases: { name: string; source: string[]; diagnostics: string[]; validate?: boolean; files?: Record<string, string[]>; roots?: string[]; sourceFamily?: string }[] }).cases
    .filter(vector => !('registeredTriggers' in vector) && vector.sourceFamily === undefined && vector.diagnostics.some(diagnostic => sharedCodes.has(diagnostic.split('@')[0])));

describe('when forwarding shared workspace parser diagnostics', () => {
    it.each(cases)('should preserve the shared diagnostics in $name', vector => {
        const workspace = new WorkspaceApplication();
        const path = vector.roots?.[0] ?? 'application.play';
        for (const [file, lines] of Object.entries(vector.files ?? { [path]: vector.source })) workspace.set(file, lines.join('\n'));
        // A vector without validation records syntax findings only, while the workspace also resolves the commands its actions name.
        const syntaxOnly = vector.validate !== true && !vector.diagnostics.some(diagnostic => diagnostic.startsWith('PLAY0195@'));
        const expected = vector.diagnostics.filter(diagnostic => sharedCodes.has(diagnostic.split('@')[0]));
        workspace.diagnosticsFor(path).filter(diagnostic => sharedCodes.has(diagnostic.code) && !(syntaxOnly && diagnostic.code === 'PLAY0195'))
            .map(diagnostic => `${diagnostic.code}@${diagnostic.location.line}`).should.deep.equal(expected);
    });
});
