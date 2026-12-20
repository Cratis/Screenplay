// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import vectors from '../../../Compiler/Conformance/diagnostics.json';
import { validateLines } from '../validation';

const interactionCode = (code: string | undefined) => /^PLAY033\d$/.test(code ?? '');
const cases = vectors.cases.filter(vector => !('files' in vector) && vector.diagnostics.some(diagnostic => interactionCode(diagnostic.split('@')[0])));

describe('when forwarding interaction reference diagnostics to Monaco', () => {
    it.each(cases)('should preserve severity and location without duplicate markers for $name', vector => {
        const diagnostics = parse(vector.source.join('\n')).diagnostics.filter(diagnostic => interactionCode(diagnostic.code));
        const expected = diagnostics.map(({ code, severity, location }) => [code, severity, location.line - 1, location.column]);
        for (const context of [undefined, { compilerDiagnostics: diagnostics }]) {
            const markers = validateLines(vector.source, context);
            markers.filter(marker => interactionCode(marker.code))
                .map(marker => [marker.code, marker.severity, marker.line, marker.startColumn]).should.deep.equal(expected);
            markers.some(marker => marker.code === 'PLAY0166' && diagnostics.some(diagnostic => diagnostic.location.line === marker.line + 1)).should.equal(false);
        }
    });
});
