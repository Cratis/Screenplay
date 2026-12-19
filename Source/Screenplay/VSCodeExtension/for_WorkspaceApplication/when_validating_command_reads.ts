// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { WorkspaceApplication } from '../WorkspaceApplication';

describe('when validating command reads in an assembled workspace', () => {
    it('should find the imported view and mark only the undeclared command key', () => {
        const application = new WorkspaceApplication();
        const path = 'change.play';
        application.set('application.play', ['module M', '  feature F', '    import "change.play"', '    import "view.play"'].join('\n'));
        application.set(path, ['slice StateChange Change', '  command Change', '    reads Row by missing'].join('\n'));
        application.set('view.play', ['slice StateView View', '  readmodel Row', '    id String'].join('\n'));

        const findings = application.diagnosticsFor(path).filter(({ code }) => code === 'PLAY0177' || code === 'PLAY0178');
        expect(findings.map(({ code, severity, location }) => [code, severity, location.path, location.line, location.column])).toEqual([
            ['PLAY0178', 'warning', path, 3, 5],
        ]);
    });
});
