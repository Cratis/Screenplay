// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';
import { DiagnosticGuidance, diagnosticGuidance, guidanceFor, withGuidance } from '../../Diagnostics/DiagnosticGuidance';

const catalog = JSON.parse(readFileSync(resolve(__dirname, '../../../../DotNET/Screenplay.Contracts/Golden/screenplay-contract.json'), 'utf8')) as {
    diagnostics: (DiagnosticGuidance & { code: string })[];
};

describe('when holding diagnostic guidance to the catalog', () => {
    it('should expose exactly the forms and hints declared in the catalog', () => {
        const expected = Object.fromEntries(catalog.diagnostics.filter(fact => fact.example !== undefined || fact.hint !== undefined)
            .map(({ code, example, hint }) => [code, { ...(example === undefined ? {} : { example }), ...(hint === undefined ? {} : { hint }) }]));
        expect(Object.keys(expected)).toContain('PLAY0158');
        expect(diagnosticGuidance).toEqual(expected);
        expect(guidanceFor('toString')).toBeUndefined();
    });

    it('should display a hint when the code has no universal example', () => {
        const display = withGuidance('Not executable', guidanceFor('PLAY0268'));
        expect(display).toContain('\nHint:');
        expect(display).toContain('command property');
        expect(display).not.toContain('Example:');
    });
});
