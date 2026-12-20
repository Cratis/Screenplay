// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { editor } from 'monaco-editor';
import { describe, expect, it } from 'vitest';
import { validate } from '../diagnostics';
import type { Monaco } from '../language';

describe('when showing a diagnostic marker', () => {
    it('preserves the code and links it to its reference entry', () => {
        const monaco = {
            MarkerSeverity: { Error: 8, Warning: 4, Info: 2 },
            Uri: { parse: (value: string) => new URL(value) },
        } as unknown as Monaco;
        const model = { getLinesContent: () => ['module Area', '  feature Work', '    slice Unknown Change'] } as editor.ITextModel;
        const [marker] = validate(monaco, model);
        expect(marker.code).toEqual({ value: 'PLAY0028', target: new URL('https://www.cratis.io/screenplay/diagnostics/#play0028') });
    });
});
