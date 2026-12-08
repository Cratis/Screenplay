// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { withGuidance } from '../../Diagnostics/DiagnosticGuidance';
import { parseForAuthoring } from '../../ScreenplayCompiler';
import { applyQuickFixEdits, findQuickFixes } from '../QuickFixes';

const feature = 'module Library\n  feature Loans\n';
const command = feature + '    slice StateChange Lending\n      command LendBook\n';

describe('when correcting unknown type names', () => {
    it.each([
        ['', 'concept Flag : Boolean', 'PLAY0008', 'Boolean', 'Bool'],
        [command, '        paid Boolean optional', 'PLAY0165', 'Boolean', 'Bool'],
        ['concept Favor : Uuid\nconcept Later : Uuid\n', 'concept Test : Boool', 'PLAY0008', 'Boool', 'Bool'],
    ])('should offer a single verified correction for %s%s', (prefix, declaration, code, unknown, replacement) => {
        const source = prefix + declaration + ' // keep me';
        const line = source.split('\n').length;
        const diagnostic = parseForAuthoring(source).diagnostics.find(diagnostic => diagnostic.code === code)!;
        expect(diagnostic.message).toContain(`; did you mean '${replacement}'?`);
        const fixes = findQuickFixes(source, { line, diagnosticCode: code });
        expect(fixes).toHaveLength(1);
        const edited = applyQuickFixEdits(source, fixes[0].edits)!;
        expect(edited).toBe(source.replace(unknown, replacement));
        expect(parseForAuthoring(edited).diagnostics).toEqual([]);
    });

    it('should warn without a suggestion or repair when two declared types are equally close', () => {
        const source = 'concept LoanId : Uuid\nconcept LoadId : Uuid\n' + command + '        loanId LoaId';
        const diagnostic = parseForAuthoring(source).diagnostics.find(diagnostic => diagnostic.code === 'PLAY0165')!;
        expect(diagnostic.message).not.toContain('did you mean');
        expect(findQuickFixes(source, { line: diagnostic.location.line, diagnosticCode: diagnostic.code })).toEqual([]);
    });

    it('should suggest a primitive only when an invalid read-model member already reports an error', () => {
        const source = feature + '    slice StateView Viewing\n      readmodel LoanView\n        returned Boolean';
        expect(parseForAuthoring(source).diagnostics).toEqual([]);
        const diagnostic = parseForAuthoring(source + '\n      readmodel Boolean\n        value String').diagnostics.find(diagnostic => diagnostic.code === 'PLAY0273')!;
        expect(diagnostic.guidance?.example).toBe('returned Bool');
    });

    it('should refuse a type name that is not close to an available type', () => {
        const source = 'concept Flag : SomethingDifferent';
        expect(findQuickFixes(source, { line: 1, diagnosticCode: 'PLAY0008' })).toEqual([]);
    });

    it('should not offer a correction when the candidate would still have an error', () => {
        const source = 'concept Flag : Boolean\nconcept Count : Integer';
        expect(findQuickFixes(source, { line: 1, diagnosticCode: 'PLAY0008' })).toEqual([]);
    });

    it('should not offer the type repair for an unrelated requested code', () => {
        const source = 'concept Flag : Boolean';
        expect(findQuickFixes(source, { line: 1, diagnosticCode: 'PLAY0165' })).toEqual([]);
    });

    it('should include the indented rule message in the displayed diagnostic', () => {
        const parsed = parseForAuthoring(command + '        quantity Int\n        validate\n          require quantity > 0 message "Quantity must be positive"');
        const diagnostic = parsed.diagnostics.find(diagnostic => diagnostic.code === 'PLAY0158')!;
        expect(withGuidance(diagnostic.message, diagnostic.guidance)).toContain('require quantity > 0\n  message "Quantity must be positive"');
    });
});
