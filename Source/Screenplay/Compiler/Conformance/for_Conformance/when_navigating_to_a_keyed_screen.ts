// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../../Files/PlayApplicationAssembly';
import { parse } from '../../ScreenplayCompiler';

const path = 'navigation-target-keys.play';
const source = readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');

// Shared with the native compiler's navigation target specification.
describe('when navigating to a keyed screen', () => {
    it.each([
        ['one document', () => parse(source, path)],
        ['an assembled application', () => compileApplication(new Map([[path, source]]))],
    ] as const)('should warn only for mismatched known address keys in %s', (_case, compile) => {
        const warnings = compile().diagnostics.filter(diagnostic => diagnostic.code === DiagnosticCodes.NavigationParameterMissesScreenKey);
        warnings.map(({ location, severity, message }) => [location.line, location.column, severity, message.includes("'id'"), message.includes("'recordId'")])
            .sort(([left], [right]) => Number(left) - Number(right)).should.deep.equal([
                [3, 5, 'warning', true, true],
                [7, 3, 'warning', true, true],
                [10, 5, 'warning', true, true],
                [34, 5, 'warning', true, true],
                [42, 5, 'warning', true, true],
                [47, 5, 'warning', true, true],
                [98, 11, 'warning', true, true],
            ]);
    });
});
