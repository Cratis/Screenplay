// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../../Files/PlayApplicationAssembly';
import { parse } from '../../ScreenplayCompiler';

const path = 'screen-lookup-names.play';
const source = readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');

// The native compiler compiles the same document.
describe('when checking screen lookup names', () => {
    it.each([
        ['one document', () => parse(source, path)],
        ['an assembled application', () => compileApplication(new Map([[path, source]]))],
    ] as const)('should warn only for known mismatches in %s', (_case, compile) => {
        const diagnostics = compile().diagnostics.filter(diagnostic =>
            diagnostic.severity === 'error' || diagnostic.code === DiagnosticCodes.ScreenSelectionMissingKey ||
            diagnostic.code === DiagnosticCodes.UnknownScreenLookupParameter);
        diagnostics.map(({ code, severity, location }) => [code, severity, location.line, location.column])
            .sort((left, right) => Number(left[2]) - Number(right[2])).should.deep.equal([
                ['PLAY1267', 'warning', 8, 5],
                ['PLAY1266', 'warning', 45, 13],
                ['PLAY1267', 'warning', 49, 9],
            ]);
    });
});
