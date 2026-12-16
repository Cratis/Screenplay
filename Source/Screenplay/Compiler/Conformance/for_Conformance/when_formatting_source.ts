// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync, readdirSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { beforeAll, describe, it } from 'vitest';
import { formatSource, FormatSourceResult, inMemoryDocumentSource, parse, resolveImports } from '../../index';

const fixtures = resolve(__dirname, '../formatting');
const samples = resolve(fixtures, '../../../../../Samples');
const inputs = readdirSync(fixtures).filter(file => file.endsWith('.input.play'));

describe('when a document ends in an unterminated blank line', () => {
    it('should not add a final newline', () => formatSource('type Record\n  name String\n   ').should.deep.equal({ success: true, text: 'type Record\n  name String' }));
});

for (const input of inputs) {
    describe(`when formatting ${input}`, () => {
        const source = readFileSync(join(fixtures, input), 'utf8');
        let result: FormatSourceResult;
        beforeAll(() => result = formatSource(source, input));

        if (input.endsWith('-refusal.input.play')) {
            it('should give a reason rather than replacement text for unsafe layout of valid syntax', () => {
                parse(source, input).success.should.be.true;
                (result.success ? '' : result.reason).should.not.be.empty;
            });
        } else {
            const expected = readFileSync(join(fixtures, input.replace('.input.play', '.expected.play')), 'utf8');
            it('should produce the shared layout', () => result.should.deep.equal({ success: true, text: expected }));
        }
    });
}

for (const folder of readdirSync(samples, { withFileTypes: true }).filter(entry => entry.isDirectory())) {
    const root = join(samples, folder.name);
    const sources = new Map(readdirSync(root, { recursive: true, encoding: 'utf8' }).filter(path => path.endsWith('.play'))
        .map(path => [path.replaceAll('\\', '/'), readFileSync(join(root, path), 'utf8')]));
    const placements = new Map(resolveImports(sources.keys(), inMemoryDocumentSource(sources)).documents.map(document => [document.path, document.placement]));
    for (const [path, source] of sources) {
        describe(`when formatting Samples/${folder.name}/${path}`, () => {
            let result: FormatSourceResult;
            beforeAll(() => result = formatSource(source, path, placements.get(path)));
            it('should keep the existing layout', () => result.should.deep.equal({ success: true, text: source }));
        });
    }
}
