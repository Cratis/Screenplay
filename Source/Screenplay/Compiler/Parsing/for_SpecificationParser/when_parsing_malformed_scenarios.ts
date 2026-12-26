// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../../ScreenplayCompiler';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';

const codes = (...lines: string[]) => parse(lines.join('\n')).diagnostics.map(diagnostic => diagnostic.code);
const inFeature = (...lines: string[]) => codes('module Orders', '  feature Delivery', ...lines.map(line => `    ${line}`));

describe('when parsing malformed scenarios', () => {
    it.each([
        ['a scenario without a name', ['scenario']],
        ['a step without a name', ['scenario Ship', '  step', '    when Place']],
        ['an unknown line in a scenario', ['scenario Ship', '  unknown', '  step Start', '    when Place']],
        ['shared setup after a step', ['scenario Ship', '  step Start', '    when Place', '  given OrderPlaced']],
        ['a checkpoint before the action', ['scenario Ship', '  step Start', '    then OrderPlaced', '    when Place']],
        ['a redelivery as the action', ['scenario Ship', '  step Start', '    when redelivered OrderPlaced to Notifier']],
        ['a step outside a scenario', ['step Start']],
        ['a scenario in a slice', ['slice StateChange Place', '  scenario Ship']],
    ])('should report %s', (_, lines) => expect(inFeature(...lines)).toContain(DiagnosticCodes.InvalidScenarioDeclaration));

    it('should report a scenario in a module', () =>
        expect(codes('module Orders', '  scenario Ship')).toContain(DiagnosticCodes.InvalidScenarioDeclaration));

    it('should report a second scenario with the same name', () =>
        expect(inFeature('scenario Ship', '  step Start', '    when Place', 'scenario Ship', '  step Start', '    when Place')).toContain(DiagnosticCodes.DuplicateScenarioName));
});
