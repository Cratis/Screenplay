// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parseFolder } from '../PlayApplicationAssembly';

const file = (path: string, scenario: string) => ({ path, source: `module Orders\n  feature Delivery\n    scenario ${scenario}\n      step Start\n        when Place` });
const duplicates = (...files: ReturnType<typeof file>[]) => parseFolder(files).diagnostics
    .filter(diagnostic => diagnostic.code === DiagnosticCodes.DuplicateScenarioName)
    .map(diagnostic => diagnostic.location.path);

describe('when a scenario is declared in two files', () => {
    it('should report the second scenario with the same name', () =>
        expect(duplicates(file('a.play', 'Ship'), file('b.play', 'Ship'))).toEqual(['b.play']));

    it('should keep scenarios with different names', () => {
        const files = [file('a.play', 'Ship'), file('b.play', 'Return')];
        expect(duplicates(...files)).toEqual([]);
        expect(parseFolder(files).value.modules[0].features[0].scenarios?.map(scenario => scenario.name)).toEqual(['Ship', 'Return']);
    });
});
