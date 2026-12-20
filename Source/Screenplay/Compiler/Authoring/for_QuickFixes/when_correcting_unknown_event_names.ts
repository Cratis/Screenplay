// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parseForAuthoring } from '../../ScreenplayCompiler';
import { applyQuickFixEdits, prepareQuickFixes } from '../QuickFixes';

const slice = 'module Shop\n  feature Orders\n    slice StateChange Checkout\n';
const production = '      command PlaceOrder\n        produces ';
const unknownEvent = DiagnosticCodes.UnknownEvent;

function corrections(source: string) {
    const line = source.split('\n').length;
    return prepareQuickFixes(source)([{ line, diagnosticCode: unknownEvent }]);
}

describe('when correcting a produced event name', () => {
    it.each([
        { publicValidation: false, declarations: '      event OrderPlaced\n' },
        { publicValidation: true, declarations: '      public event AuditRecorded\n      event OrderPlaced\n' },
    ])('should replace the reference without declaring an event (public validation: $publicValidation)', ({ publicValidation, declarations }) => {
        const source = slice + declarations + production + 'OrderPlaecd // keep the existing contract';
        expect(parseForAuthoring(source).diagnostics.some(diagnostic => diagnostic.code === unknownEvent)).toBe(publicValidation);
        const fixes = corrections(source);
        expect(fixes).toHaveLength(1);
        const edited = applyQuickFixEdits(source, fixes[0].edits)!;
        expect(edited).toBe(source.replace('produces OrderPlaecd', 'produces OrderPlaced'));
        expect(parseForAuthoring(edited).diagnostics.some(diagnostic => diagnostic.code === unknownEvent)).toBe(false);
    });

    it.each([
        { reason: 'the reference names an import', source: 'import Outside.OrderPlaecd\n' + slice + '      event OrderPlaced\n' + production + 'OrderPlaecd' },
        { reason: 'two declarations are equally close', source: slice + '      event OrderSent\n      event OrderBent\n' + production + 'OrderDent' },
        { reason: 'the typo appears twice on the line', source: slice + '      event OrderPlaced\n' + production + 'OrderPlaecd // written as OrderPlaecd' },
    ])('should not offer a correction when $reason', ({ source }) => {
        expect(corrections(source)).toEqual([]);
    });
});
