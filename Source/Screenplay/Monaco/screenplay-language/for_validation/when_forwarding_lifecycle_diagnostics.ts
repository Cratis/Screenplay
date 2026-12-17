// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { validateLines } from '../validation';

const source = [
    'import External.Invoice',
    'workflow Collect',
    '  for Invoice',
    '  trigger Start manual',
    '    next -> Merge',
    '  join Merge all',
    '  approval Review by MissingReviewer',
];

describe('when validating a workflow in the editor', () => {
    it('should preserve the severity and line of lifecycle findings', () => {
        const issues = validateLines(source).filter(issue => /^PLAY08(?:4\d|5[01])$/.test(issue.code ?? ''));
        expect(issues.map(({ code, line, severity }) => ({ code, line, severity }))).toEqual([
            { code: 'PLAY0851', line: 6, severity: 'error' },
            { code: 'PLAY0849', line: 6, severity: 'warning' },
            { code: 'PLAY0845', line: 6, severity: 'warning' },
            { code: 'PLAY0850', line: 5, severity: 'information' },
        ]);
    });
});
