// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync, readdirSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { describe, expect, it } from 'vitest';
import { toSyntaxJson } from '../../Syntax/SyntaxJson';
import { parsePlacedDocuments } from '../PlayApplicationAssembly';
import { inMemoryDocumentSource } from '../PlayDocumentSource';
import { resolveImports } from '../PlayImports';

const samples = resolve(__dirname, '../../../../../Samples');

function deepFreeze<T>(value: T, seen = new WeakSet<object>()): T {
    if (typeof value !== 'object' || value === null) return value;
    if (seen.has(value)) return value;
    seen.add(value);
    for (const child of Object.values(value)) deepFreeze(child, seen);
    Object.freeze(value);
    return value;
}

describe('when assembling frozen per-document parses', () => {
    it.each(readdirSync(samples, { withFileTypes: true }).filter(entry => entry.isDirectory()).map(entry => entry.name))('should preserve the %s sample without mutating any document parse', sample => {
        const directory = join(samples, sample);
        const files = new Map(readdirSync(directory, { recursive: true, encoding: 'utf8' }).filter(path => path.endsWith('.play')).sort().map(path => [path, readFileSync(join(directory, path), 'utf8')]));
        const { documents } = resolveImports(files.keys(), inMemoryDocumentSource(files));
        const uncached = parsePlacedDocuments(documents);
        const frozen = parsePlacedDocuments(documents, undefined, false, {
            captured: (_document, _languages, capture) => capture(),
            parsed: (_document, _fingerprint, _languages, parse) => deepFreeze(parse()),
        });
        expect({ ...frozen, value: toSyntaxJson(frozen.value) }).toEqual({ ...uncached, value: toSyntaxJson(uncached.value) });
    });
});
