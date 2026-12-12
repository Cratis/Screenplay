// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createHash } from 'node:crypto';
import { mkdir, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import * as path from 'node:path';
import { deserialize, serialize } from 'node:v8';
import { DocumentSymbols, scanDocument } from '@cratis/screenplay-language';

const prefix = 'document-symbols-';

// Scans a file's text for the names it declares.
export type ScanSymbols = (text: string) => DocumentSymbols;

export const scanText: ScanSymbols = text => scanDocument(text.split(/\r?\n/));

// What the files of a workspace declared when the extension last read them, kept in the extension's workspace
// storage so reopening an unchanged application does not scan every file again. What a scan returns depends only
// on the text and the code that scans it, so an entry is keyed by the hash of the text and the store by the
// version of the extension: an edit misses, and a new version starts empty. Entries are stored serialized and
// read back per lookup, so no two files share one object. A store that cannot be read is treated as empty.
export class SymbolStore {
    readonly #file: string;
    #entries = new Map<string, Uint8Array>();
    #used = new Map<string, Uint8Array>();
    #changed = false;

    private constructor(readonly folder: string, readonly version: string) {
        this.#file = path.join(folder, `${prefix}${encodeURIComponent(version)}.bin`);
    }

    // Opens the store for this version in a folder, discarding what other versions left there.
    static async open(folder: string, version: string): Promise<SymbolStore> {
        const store = new SymbolStore(folder, version);
        try {
            const entries: unknown = deserialize(await readFile(store.#file));
            if (entries instanceof Map) store.#entries = entries as Map<string, Uint8Array>;
        } catch {
            store.#entries = new Map();
        }
        try {
            const stale = (await readdir(folder)).filter(name => name.startsWith(prefix) && path.join(folder, name) !== store.#file);
            await Promise.all(stale.map(name => rm(path.join(folder, name), { force: true })));
        } catch {
            // Nothing stored yet.
        }
        return store;
    }

    // The symbols of a text: what was stored for it, or a fresh scan.
    readonly scan: ScanSymbols = text => {
        const key = createHash('sha256').update(text).digest('base64');
        const stored = this.#used.get(key) ?? this.#entries.get(key);
        if (stored !== undefined) {
            try {
                const symbols = deserialize(stored) as DocumentSymbols;
                this.#used.set(key, stored);
                return symbols;
            } catch {
                this.#entries.delete(key);
            }
        }
        const symbols = scanText(text);
        this.#used.set(key, serialize(symbols));
        this.#changed = true;
        return symbols;
    };

    // Writes the entries looked up since the last save, so texts no longer in the workspace are dropped.
    async save(): Promise<void> {
        if (!this.#changed && this.#used.size === this.#entries.size) return;
        this.#entries = this.#used;
        this.#used = new Map();
        this.#changed = false;
        try {
            await mkdir(this.folder, { recursive: true });
            await writeFile(this.#file, serialize(this.#entries));
        } catch {
            // The store only saves time; without it every file is scanned as before.
        }
    }
}
