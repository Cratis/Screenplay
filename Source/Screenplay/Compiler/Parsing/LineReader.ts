// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { isBlank, SourceLine } from './SourceLine';

// Walks the lines of a document forward. Significant reads skip blank lines; a raw read takes the next line
// as it is, which is how a fenced code block keeps its blank lines.
export class LineReader {
    #index = 0;

    constructor(private readonly lines: readonly SourceLine[]) {}

    get atEnd(): boolean {
        return this.lines.slice(this.#index).every(isBlank);
    }

    // Independent lookahead must not consume the committed parser's source.
    fork(): LineReader {
        const reader = new LineReader(this.lines);
        reader.#index = this.#index;
        return reader;
    }

    peekSignificant(view?: (line: SourceLine) => SourceLine): SourceLine | undefined {
        while (this.#index < this.lines.length) {
            const rawLine = this.lines[this.#index];
            const line = view?.(rawLine) ?? rawLine;
            if (!isBlank(line)) return line;
            this.#index++;
        }
        return undefined;
    }

    takeSignificant(view?: (line: SourceLine) => SourceLine): SourceLine {
        const line = this.peekSignificant(view);
        if (line === undefined) {
            throw new Error('There is no significant line left to take');
        }
        this.#index++;
        return line;
    }

    takeRaw(): SourceLine | undefined {
        return this.#index < this.lines.length ? this.lines[this.#index++] : undefined;
    }
}
