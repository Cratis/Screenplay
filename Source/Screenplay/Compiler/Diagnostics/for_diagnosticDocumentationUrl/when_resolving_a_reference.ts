// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { diagnosticDocumentationUrl } from '../diagnosticDocumentationUrl';

describe('when resolving a diagnostic reference', () => {
    it('should point to the published anchor for the code', () => {
        expect(diagnosticDocumentationUrl('PLAY0836')).toBe('https://www.cratis.io/screenplay/diagnostics/#play0836');
    });

    it.each([undefined, 'Other001', 'PLAY0836/extra'])('should not invent an anchor for %s', code => {
        expect(diagnosticDocumentationUrl(code)).toBeUndefined();
    });
});
