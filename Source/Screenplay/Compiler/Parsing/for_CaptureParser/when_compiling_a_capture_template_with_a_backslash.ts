// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { parseCaptureSource } from '../../ScreenplayCompiler';

describe('when compiling a capture template with a backslash', () => {
    const result = parseCaptureSource('capture Feed\n  map\n    label = `\\${id}`');

    it('should compile without diagnostics', () => {
        result.diagnostics.should.deep.equal([]);
    });

    it('should keep the backslash before the interpolated property', () => {
        const mapping = result.value?.[0].map?.[0];
        const template = mapping?.kind === 'CaptureMapEntrySyntax' && mapping.source;
        const parts = template && template.kind === 'TemplateExpressionSyntax'
            ? template.parts.map(part => part.kind === 'TemplateTextSyntax' ? part.text
                : part.expression.kind === 'PathExpressionSyntax' ? part.expression.path : undefined)
            : [];
        parts.should.deep.equal(['\\', 'id']);
    });
});
