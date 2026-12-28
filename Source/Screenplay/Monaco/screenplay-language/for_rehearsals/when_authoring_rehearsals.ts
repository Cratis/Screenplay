// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { planCompletions } from '../completion-planner';
import { scanDocument } from '../symbols';
import { validateLines } from '../validation';
import { declarationHeaders } from '../declarations';
import { keywordDocs } from '../keyword-docs';
import { clauseKeywords, constructKeywords } from '../language';

const source = [
    'audience Preview',
    '',
    'rehearsal Staging',
    '    description "Against partners\' test systems"',
    '    grants Preview',
    '    suspends Payments/Settlement',
    '',
    'rehearsal Load-Test',
    '',
    'system PartnerApi',
    '    setting baseUrl = "https://api.partner.com"',
    '    setting baseUrl in load-test = "https://sandbox.partner.com"',
    '',
    'module Payments',
    '    feature Settlement',
    '        slice StateChange SettleInvoice',
    '            event InvoiceSettled',
    '                invoiceId Uuid',
].join('\n').split('\n');

function plan(lineIndex: number, textBefore: string) {
    const lines = [...source];
    lines[lineIndex] = textBefore;
    return planCompletions(lines, lineIndex, textBefore, scanDocument(lines));
}

describe('when authoring rehearsals', () => {
    it('should scan the declared rehearsals', () => expect(scanDocument(source).rehearsals.map(rehearsal => rehearsal.name)).toEqual(['Staging', 'Load-Test']));
    it('should complete audiences after grants', () => expect(plan(4, '    grants ').kind).toBe('audiences'));
    it('should complete rehearsals after a setting names one', () => expect(plan(11, '    setting baseUrl in ').kind).toBe('rehearsals'));

    it('should offer the preset inside a rehearsal', () => {
        const planned = plan(5, '    ');
        expect(planned.kind === 'entries' ? planned.entries.map(entry => entry.label) : []).toEqual(expect.arrayContaining(['description', 'grants', 'suspends']));
    });

    it('should offer the rehearsal setting forms inside a system', () => {
        const planned = plan(11, '    ');
        expect(planned.kind === 'entries' ? planned.entries.map(entry => entry.label) : []).toEqual(expect.arrayContaining(['setting in rehearsal', 'setting in rehearsal from secret']));
    });

    it('should offer a rehearsal at the top level', () => {
        const planned = plan(1, '');
        expect(planned.kind === 'entries' ? planned.entries.map(entry => entry.label) : []).toContain('rehearsal');
    });

    it('should document and highlight the keywords', () => {
        expect(constructKeywords).toContain('rehearsal');
        for (const word of ['grants', 'suspends']) expect(clauseKeywords).toContain(word);
        for (const word of ['rehearsal', 'grants', 'suspends']) expect(keywordDocs[word]).toBeTruthy();
        expect(keywordDocs.setting).toContain('in <Rehearsal>');
    });

    it('should find the rehearsal declarations', () => expect(declarationHeaders(source).filter(header => header.keyword === 'rehearsal').map(header => header.name)).toEqual(['Staging', 'Load-Test']));

    // Neither rehearsal says who may select it, which is reported as information only.
    it('should not flag the rehearsal lines', () => expect(validateLines(source).filter(issue => issue.severity !== 'information' && /rehearsal|grants|suspends| in load-test/.test(source[issue.line] ?? ''))).toEqual([]));

    it('should surface an undeclared rehearsal from the shared parser', () => {
        const lines = [...source];
        lines[11] = '    setting baseUrl in Demo = "https://sandbox.partner.com"';
        expect(validateLines(lines).map(issue => issue.code)).toContain('PLAY1219');
    });
});
