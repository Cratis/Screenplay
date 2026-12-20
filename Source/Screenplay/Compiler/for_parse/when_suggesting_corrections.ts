// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { parse } from '../ScreenplayCompiler';

const prefix = 'module M\n  feature F\n    slice Automation S\n';

const cases = [
    ['      public event AuditRecorded\n      event OrderPlaced\n      command PlaceOrder\n        produces OrderPlaecd', DiagnosticCodes.UnknownEvent, 'OrderPlaced'],
    ['      readmodel OrderView\n        amount Int\n      command PlaceOrder\n        amount Int\n        reads OrderVew by amount', DiagnosticCodes.UnknownReadModel, 'OrderView'],
    ['      event OrderPlaced\n        amount Int\n      command PlaceOrder\n        amount Int\n        produces OrderPlaced\n          amunt = amount', DiagnosticCodes.UnknownEventField, 'amount'],
    ['      comand PlaceOrder', DiagnosticCodes.UnknownSliceDirective, 'command'],
];

describe('when suggesting corrections in diagnostics', () => {
    it.each(cases)('should suggest the nearest spelling for %s', (body, code, replacement) => {
        const messages = parse(prefix + body).diagnostics.filter(diagnostic => diagnostic.code === code).map(diagnostic => diagnostic.message);
        expect(messages).toEqual([expect.stringContaining(`did you mean '${replacement}'?`)]);
    });
});
