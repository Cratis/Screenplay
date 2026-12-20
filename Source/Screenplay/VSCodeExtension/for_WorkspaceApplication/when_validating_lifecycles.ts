// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { WorkspaceApplication } from '../WorkspaceApplication';

const path = 'workflow.play';
const source = [
    'workflow Collect',
    '  for Invoice',
    '  trigger Start manual',
    '    next -> Missing',
].join('\n');

describe('when validating a workflow with declarations in another file', () => {
    it('should resolve the subject and keep the unknown node on the edge in the workflow file', () => {
        const application = new WorkspaceApplication();
        application.set('application.play', 'import "model.play"\nimport "workflow.play"');
        application.set('model.play', 'import External.Invoice');
        application.set(path, source);
        const findings = application.diagnosticsFor(path).filter(({ code }) => code === 'PLAY0846' || code === 'PLAY0851');
        expect(findings.map(({ code, location }) => [code, location.path, location.line, location.column])).toEqual([
            ['PLAY0846', path, 4, 5],
        ]);
    });
});
