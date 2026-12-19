// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';
import { scanDocument } from '../symbols';
import { validateLines } from '../validation';
import { keywordDocs } from '../keyword-docs';
import { clauseKeywords } from '../language';

const source = [
    'audience Rehearsers',
    'audience Testers',
    '',
    'policy RehearsalUsers',
    '    require role "Tester"',
    '',
    'rehearsal Staging',
    '    available for Rehearsers',
    '    authorize RehearsalUsers',
    '    overrides narrow for Testers',
    '        authorize RehearsalUsers',
    '',
    'rehearsal Demo',
].join('\n').split('\n');

function plan(lineIndex: number, textBefore: string) {
    const lines = [...source];
    lines[lineIndex] = textBefore;
    return planCompletions(lines, lineIndex, textBefore, scanDocument(lines));
}

const labels = (planned: ReturnType<typeof plan>) => (planned.kind === 'entries' ? planned.entries.map(entry => entry.label) : []);

describe('when authoring rehearsal access', () => {
    it('should complete audiences after available for', () => expect(plan(7, '    available for ').kind).toBe('audiences'));
    it('should complete audiences after overrides', () => expect(plan(9, '    overrides widen for ').kind).toBe('audiences'));
    it('should complete policies after authorize', () => expect(plan(8, '    authorize ').kind).toBe('policies'));
    it('should offer the access lines inside a rehearsal', () => expect(labels(plan(11, '    '))).toEqual(expect.arrayContaining(['available for', 'authorize', 'overrides narrow', 'overrides widen'])));
    it('should offer authorize under the overrides', () => expect(labels(plan(11, '        '))).toEqual(['authorize']));
    it('should document and highlight the permissions', () => expect(['narrow', 'widen'].every(word => clauseKeywords.includes(word) && Boolean(keywordDocs[word]))).toBe(true));
    it('should not flag the access lines', () => expect(validateLines(source).filter(issue => issue.line >= 6 && issue.line <= 10)).toEqual([]));
    it('should report the rehearsal nobody may select as information', () => expect(validateLines(source).filter(issue => issue.code === 'PLAY1223').map(issue => [issue.line, issue.severity])).toEqual([[12, 'information']]));

    it('should surface an undeclared policy from the shared parser', () => {
        const lines = [...source];
        lines[8] = '    authorize Missing';
        expect(validateLines(lines).map(issue => issue.code)).toContain('PLAY1221');
    });

    it('should flag both rehearsal access clauses that name a policy needing a subject', () => {
        const lines = [...source];
        lines[4] = '    require claim "owner" matches subject';
        expect(validateLines(lines).filter(issue => issue.code === 'PLAY1259').map(issue => [issue.line, issue.severity]))
            .toEqual([[8, 'error'], [10, 'error']]);
    });
});
