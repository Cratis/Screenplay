// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { parse } from '@cratis/screenplay-compiler';
import { describe, expect, it } from 'vitest';
import { expressionText } from '../expressionText';

describe('when displaying arithmetic values', () => {
    it.each(['paid + credit', 'paid - credit - fee'])('should display the left operand of %s', operand => {
        const source = `module Lending\n  feature Loans\n    slice StateChange Borrowing\n      command BorrowBook\n        paid Int\n        credit Int\n        fee Int\n        total Int\n        validate\n          require ${operand} <= total\n`;
        const command = parse(source).value!.modules[0].features[0].slices[0].commands[0];
        const validation = command.validations[0] as unknown as { requirements: { condition: { leftExpression: Parameters<typeof expressionText>[0] } }[] };
        expect(expressionText(validation.requirements[0].condition.leftExpression)).toBe(operand);
    });
});
