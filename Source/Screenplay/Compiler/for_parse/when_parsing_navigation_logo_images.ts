// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '../ScreenplayCompiler';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';

const document = (image: string) => `layout Shell\n  category application\n  outlet brand of navigation\n    logo image ${JSON.stringify(image)} title "Brand"`;

describe('when parsing navigation logo images', () => {
    it.each(['', 'data:image/svg+xml;base64,PHN2Zy8+', 'HTTPS://example.com/logo.svg', 'http://example.com/logo.svg', '/assets/logos/logo.SVG?v=2#mark'])('should accept %s without a warning', image => {
        const result = parse(document(image));
        expect(result.diagnostics).toEqual([]);
        expect(result.value.layouts?.[0].outlets?.[0].logo?.image).toEqual(image);
    });

    it.each(['logo.svg', '/logo.svg', 'assets/logo.svg', '//cdn.example.com/logo.svg', 'file:///logo.svg', 'javascript:example', '/assets/', '/assets/a//logo.svg', '/assets/../logo.svg', '/assets/.logo.svg', '/assets/logo%2esvg', '/assets/c:/logo.svg', '/assets/a\\logo.svg', '/assets/logo.txt'])('should warn about %s without changing it', image => {
        const result = parse(document(image));
        expect(result.success).toBe(true);
        expect(result.diagnostics.map(diagnostic => [diagnostic.code, diagnostic.severity, diagnostic.location.line])).toEqual([[DiagnosticCodes.UnsupportedNavigationLogoImage, 'warning', 4]]);
        expect(result.value.layouts?.[0].outlets?.[0].logo?.image).toEqual(image);
    });
});
