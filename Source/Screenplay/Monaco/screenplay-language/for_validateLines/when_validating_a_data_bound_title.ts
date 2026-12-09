// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { validateLines } from '../validation';

describe('when validating a data-bound title', () => {
    it('should mark a missing title property as an error on the title', () => {
        const lines = [
            'module Projects',
            '  feature Tracking',
            '    slice StateView Details',
            '      readmodel ProjectView',
            '        name String',
            '      query GetProject => ProjectView optional',
            '      screen Project',
            '        title "Project" from data ProjectView.missing',
            '        data ProjectView via query GetProject',
        ];
        const issue = validateLines(lines).find(issue => issue.code === 'PLAY1194')!;
        issue.line.should.equal(7);
        issue.severity.should.equal('error');
    });
});
