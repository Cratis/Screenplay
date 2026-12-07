// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parse } from '@cratis/screenplay-compiler';
import { describe, expect, it } from 'vitest';
import { expressionText } from '../expressionText';

describe('when displaying clock production values', () => {
    it.each(['today + 14 days', 'date of now', 'now - 2 hours'])('should display the mapping source %s', operand => {
        const source = `module Lending\n  feature Loans\n    slice StateChange Borrowing\n      command BorrowBook\n        produces BookBorrowed\n          dueBy = ${operand}\n`;
        const command = parse(source).value!.modules[0].features[0].slices[0].commands[0];
        expect(expressionText(command.produces[0].mappings[0].source)).toBe(operand);
    });
});
