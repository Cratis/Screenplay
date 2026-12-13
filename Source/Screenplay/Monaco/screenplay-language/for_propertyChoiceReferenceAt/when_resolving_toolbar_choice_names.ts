// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { propertyChoiceReferenceAt } from '../property-choice-authoring';

const lines = readFileSync(new URL('../../../Compiler/Conformance/property-choices.play', import.meta.url), 'utf8').split('\n');

describe('when resolving toolbar choice names', () => {
    it.each([
        ['related', 'related ItemId[]'], ['PickerRows', 'query PickerRows => Row[]'], ['name', 'name String'],
        ['itemId', 'itemId ItemId identifier'], ['rowId', 'rowId ItemId key'],
    ])('should resolve %s to its typed declaration', (name, declaration) => {
        const sourceLine = lines.findIndex(line => line.includes('from query PickerRows show') && line.split(' ').includes(name));
        const column = lines[sourceLine].indexOf(name) + 1;
        const reference = propertyChoiceReferenceAt(lines, sourceLine, { startColumn: column, endColumn: column + name.length });
        const targetLine = lines.findIndex(line => line.trim() === declaration);
        expect(reference?.target).toEqual({ name, location: { path: 'current.play', line: targetLine + 1, column: lines[targetLine].indexOf(name) + 1 } });
    });
});
