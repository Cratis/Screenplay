// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { afterAll, beforeAll, describe, expect, it, vi } from 'vitest';
import { scanDocument } from '@cratis/screenplay-language';
import { SymbolStore } from '../SymbolStore';

const scans = vi.hoisted(() => ({ count: 0 }));

vi.mock('@cratis/screenplay-language', async importOriginal => {
    const original = await importOriginal<typeof import('@cratis/screenplay-language')>();
    return { ...original, scanDocument: (lines: string[]) => { scans.count++; return original.scanDocument(lines); } };
});

const samples = resolve(__dirname, '../../../../Samples');

function playFiles(folder: string): string[] {
    return readdirSync(folder, { withFileTypes: true, recursive: true })
        .filter(entry => entry.isFile() && entry.name.endsWith('.play'))
        .map(entry => readFileSync(join(entry.parentPath, entry.name), 'utf8'));
}

// What every sample file declares is stored by one session and read back by the next.
describe('when reopening a workspace', () => {
    const texts = playFiles(samples);
    let folder: string;
    let reopened: SymbolStore;
    let scansOnReopen: number;

    beforeAll(async () => {
        folder = mkdtempSync(join(tmpdir(), 'symbol-store-'));
        writeFileSync(join(folder, 'document-symbols-0.0.1.bin'), 'left by an older version');
        const first = await SymbolStore.open(folder, '1.0.0');
        texts.forEach(text => first.scan(text));
        first.scan('module Removed');
        await first.save();

        const second = await SymbolStore.open(folder, '1.0.0');
        texts.forEach(text => second.scan(text));
        await second.save();

        reopened = await SymbolStore.open(folder, '1.0.0');
        scans.count = 0;
        texts.forEach(text => reopened.scan(text));
        scansOnReopen = scans.count;
    });

    afterAll(() => rmSync(folder, { recursive: true, force: true }));

    it('should hold the sample files', () => expect(texts.length).toBeGreaterThan(100));
    it('should not scan an unchanged file again', () => expect(scansOnReopen).toBe(0));
    it('should read back exactly what a scan returns', () => texts.forEach(text => expect(reopened.scan(text)).toStrictEqual(scanDocument(text.split(/\r?\n/)))));
    it('should give each lookup its own symbols', () => expect(reopened.scan(texts[0])).not.toBe(reopened.scan(texts[0])));
    it('should scan a text no longer in the workspace', () => {
        scans.count = 0;
        reopened.scan('module Removed');
        expect(scans.count).toBe(1);
    });
    it('should scan a changed file', () => {
        scans.count = 0;
        reopened.scan(`${texts[0]}\n`);
        expect(scans.count).toBe(1);
    });
    it('should discard what another version stored', () => expect(readdirSync(folder)).toEqual(['document-symbols-1.0.0.bin']));

    describe('and the store cannot be read', () => {
        let symbols: unknown;

        beforeAll(async () => {
            writeFileSync(join(folder, 'document-symbols-1.0.0.bin'), 'corrupt');
            symbols = (await SymbolStore.open(folder, '1.0.0')).scan(texts[0]);
        });

        it('should scan the file', () => expect(symbols).toStrictEqual(scanDocument(texts[0].split(/\r?\n/))));
    });
});
