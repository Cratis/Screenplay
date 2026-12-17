// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { WorkspaceApplication } from '../WorkspaceApplication';

describe('when validating projections in an assembled workspace', () => {
    it('should report an additional builder on its declaration in the imported slice', () => {
        const application = new WorkspaceApplication();
        const path = 'second.play';
        application.set('application.play', [
            'module M', '  feature F', '    import "first.play"', '    import "second.play"',
        ].join('\n'));
        application.set('first.play', [
            'slice StateView First', '  event E', '  readmodel Row', '    id String', '  projection First => Row', '    from E',
        ].join('\n'));
        application.set(path, ['slice StateView Second', '  event F', '  projection Second => Row', '    from F'].join('\n'));

        const findings = application.diagnosticsFor(path).filter(({ code }) => code === 'PLAY0191');
        expect(findings.map(({ severity, location }) => [severity, location.path, location.line, location.column])).toEqual([
            ['error', path, 3, 3],
        ]);
    });
});
