// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parseForAuthoring } from '../../ScreenplayCompiler';

const reaction = [
    'module Orders',
    '  feature Handling',
    '    slice Automation Handle',
    '      reaction Handle',
];

const cases = [
    { name: 'an imported signal', before: ['import External.Signal'], trigger: 'when Signal', body: ['payload'], expected: [] },
    { name: 'an extension system signal', before: ['system Broker', '  extension "messaging"'], trigger: 'when Broker.Signal', body: ['payload'], expected: [] },
    { name: 'a declared untyped value', before: ['trigger Signal', '  payload'], trigger: 'when Signal', body: ['payload'], expected: [] },
    { name: 'a declared typed value', before: ['trigger Signal', '  payload String'], trigger: 'when Signal', body: ['payload'], expected: [] },
    { name: 'a built-in signal with no values', before: [], trigger: 'when Startup', body: ['payload'], expected: [DiagnosticCodes.UnknownTriggerData] },
    { name: 'a registered signal with an explicit value shape', before: [], trigger: 'when Signal', body: ['payload'], registered: ['other'], expected: [DiagnosticCodes.UnknownTriggerData] },
    { name: 'an invocation of an imported command', before: ['import External.Refresh'], trigger: 'when Startup', body: ['invokes Refresh'], expected: [] },
    { name: 'a key accepted by a named trigger read', before: ['import External.View', 'trigger Signal', '  key Uuid'], trigger: 'when Signal', body: ['key', 'reads View by key'], expected: [] },
    { name: 'a clock read without a key', before: ['import External.View'], trigger: 'at 08:00', body: ['reads View'], expected: [] },
    { name: 'a clock read with a key', before: ['import External.View'], trigger: 'at 08:00', body: ['key Uuid', 'reads View by key'], expected: [DiagnosticCodes.ClockTriggerReadsKey, DiagnosticCodes.ClockTriggerValue] },
];

const codes = new Set<string>([DiagnosticCodes.UnknownTrigger, DiagnosticCodes.UnknownTriggerData, DiagnosticCodes.UnknownCommand, DiagnosticCodes.UnknownReadModel,
    DiagnosticCodes.UnknownReactionReadsKey, DiagnosticCodes.ClockTriggerReadsKey, DiagnosticCodes.ClockTriggerValue]);

describe('when validating reaction trigger references', () => {
    it.each(cases)('should validate $name', ({ before, trigger, body, registered, expected }) => {
        const source = [...before, ...reaction, `        ${trigger}`, ...body.map(line => `          ${line}`)].join('\n');
        const shapes = registered === undefined ? undefined : new Map([['Signal', registered]]);
        const diagnostics = parseForAuthoring(source, undefined, undefined, true, undefined, undefined, shapes).diagnostics;
        diagnostics.filter(diagnostic => codes.has(diagnostic.code)).map(diagnostic => diagnostic.code).should.deep.equal(expected);
    });
});
