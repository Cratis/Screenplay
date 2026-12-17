// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';
import { scanDocument } from '../symbols';
import { declarationHeaders } from '../declarations';
import { diagnosticCodes } from '../diagnostic-codes';
import { validateLines } from '../validation';

const source = [
    'role Member',
    '',
    'role billing:Approver',
    '',
    'role Maintainer',
    '    carries Member',
    '    ',
].join('\n').split('\n');

function plan(lineIndex: number, textBefore: string) {
    const lines = [...source];
    lines[lineIndex] = textBefore;
    return planCompletions(lines, lineIndex, textBefore, scanDocument(lines));
}

describe('when authoring roles', () => {
    it('should scan the declared roles, names with colons included', () => expect(scanDocument(source).roles.map(role => role.name)).toEqual(['Member', 'billing:Approver', 'Maintainer']));
    it('should find each role declaration header', () => expect(declarationHeaders(source).filter(header => header.keyword === 'role').map(header => header.name)).toEqual(['Member', 'billing:Approver', 'Maintainer']));
    it('should offer what a role body holds', () => {
        const offered = plan(6, '    ');
        expect(offered.kind === 'entries' ? offered.entries.map(entry => entry.label) : []).toEqual(['description', 'carries', 'operator only']);
    });
    it('should offer the declared roles after carries', () => expect(plan(6, '    carries ').kind).toEqual('roles'));
    it('should surface the role carry error on the carrying declaration', () => {
        const issues = validateLines(['role Reader', '  carries Operator', 'role Operator', '  operator only']);
        expect(issues.filter(issue => issue.code === diagnosticCodes.assignableRoleCarriesOperatorOnlyRole)).toMatchObject([{ line: 0, severity: 'error' }]);
    });
});
