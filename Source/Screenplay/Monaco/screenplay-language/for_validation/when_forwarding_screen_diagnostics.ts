// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes, parse } from '@cratis/screenplay-compiler';
import { describe, it } from 'vitest';
import { validateLines } from '../validation';

const lines = ['screen Browse', '  on click', '    open dialog screen Missing'];
const { DesignOnlyScreen, UnknownDialogScreen } = DiagnosticCodes;

describe('when forwarding screen diagnostics', () => {
    const diagnostics = parse(lines.join('\n')).diagnostics;
    it.each([false, true])('forwards each diagnostic once with compiler diagnostics supplied: %s', supplied => {
        const issues = validateLines(lines, supplied ? { compilerDiagnostics: diagnostics } : {});
        issues.filter(issue => issue.code === DesignOnlyScreen || issue.code === UnknownDialogScreen)
            .map(issue => [issue.code, issue.severity, issue.line, issue.startColumn]).should.deep.equal([
                [DesignOnlyScreen, 'information', 0, 1],
                [UnknownDialogScreen, 'warning', 2, 5],
            ]);
    });
});
