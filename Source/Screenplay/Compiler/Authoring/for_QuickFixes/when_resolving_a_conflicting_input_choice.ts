// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { parseForAuthoring } from '../../ScreenplayCompiler';
import { applyQuickFixEdits, findQuickFixes } from '../QuickFixes';

const choice = 'choose itemId from query PickerRows show name';
const parameter = 'parameter itemId from item.rowId';
const sibling = 'choose itemId from query PickerRows show rowId';
const fixture = readFileSync(new URL('../../Conformance/property-choices.play', import.meta.url), 'utf8');

describe('when resolving a conflicting input choice', () => {
    it.each(['\n', '\r\n'])('should remove exactly one side of the conflict', ending => {
        const source = fixture.replace(choice, `${choice}\n            ${parameter}`).replaceAll('\n', ending);
        const diagnostic = parseForAuthoring(source).diagnostics.find(diagnostic => diagnostic.code === 'PLAY1229')!;
        const fixes = findQuickFixes(source, { line: diagnostic.location.line, diagnosticCode: diagnostic.code });
        const candidates = fixes.map(fix => applyQuickFixEdits(source, fix.edits)!);
        expect(candidates).toEqual([
            source.replace(`            ${choice}${ending}`, ''),
            source.replace(`            ${parameter}${ending}`, ''),
        ]);
        expect(candidates.every(candidate => candidate.includes(sibling) && !parseForAuthoring(candidate).diagnostics.some(diagnostic => diagnostic.code === 'PLAY1229'))).toBe(true);
    });

    it('should verify alternatives against imported commands', () => {
        const source = fixture.replace(choice, `${choice}\n            ${parameter}`);
        const commandStart = source.indexOf('    slice StateChange');
        const screenStart = source.indexOf('    slice StateView');
        const command = source.slice(commandStart, screenStart).replace(/^ {4}/gm, '');
        const screen = source.slice(0, commandStart) + '    import "./retry.play"\n' + source.slice(screenStart);
        const documents = new Map([['screen.play', screen], ['retry.play', command]]);
        expect(findQuickFixes(screen, { path: 'screen.play', documents, diagnosticCode: 'PLAY1229' })).toHaveLength(2);
    });

    it('should not delete a comment attached to the removed line', () => {
        const source = fixture.replace(choice, `${choice} // user chooses a retry target\n            ${parameter}`);
        const fixes = findQuickFixes(source, { diagnosticCode: 'PLAY1229' });
        expect(fixes.map(fix => applyQuickFixEdits(source, fix.edits))).toEqual([source.replace(`            ${parameter}\n`, '')]);
    });

    it('should not offer edits when the choice no longer conflicts', () => {
        expect(findQuickFixes(fixture, { diagnosticCode: 'PLAY1229' })).toEqual([]);
    });

    it('should not offer edits against a stale workspace snapshot', () => {
        const source = fixture.replace(choice, `${choice}\n            ${parameter}`);
        const path = 'screen.play';
        const documents = new Map([[path, fixture]]);
        expect(findQuickFixes(source, { path, documents, diagnosticCode: 'PLAY1229' })).toEqual([]);
    });

    it('should not offer a repair at a nonconflicting choice beside a conflict', () => {
        const nonconflicting = 'choose related from query PickerRows show rowId';
        const source = fixture.replace(choice, `${choice}\n            ${parameter}\n            ${nonconflicting}`);
        const line = source.split('\n').findIndex(row => row.trim() === nonconflicting) + 1;
        expect(findQuickFixes(source, { line, diagnosticCode: 'PLAY1229' })).toEqual([]);
    });

    it('should withhold edits when neither alternative makes the document compile', () => {
        const source = fixture.replace(choice, `${choice}\n            ${parameter}`)
            .replace(sibling, 'choose unknown from query PickerRows show rowId');
        expect(findQuickFixes(source, { diagnosticCode: 'PLAY1229' })).toEqual([]);
    });
});
