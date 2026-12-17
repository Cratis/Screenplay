// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { documentPlacement, PlayPlacement } from '../Files/PlayPlacement';
import { CapturedStreamCandidates } from './CapturedStreamCandidates';
import { sourceContext } from './SourceOptionsParser';
import { parseApplication } from './ScreenplayParser';
import { SourceLine } from './SourceLine';

// One noncommitting real parse per immutable document, without stream candidates. Commands retain
// legacy properties; the parser owns leaf/block/fence rules. Capture never calls itself recursively.
export class CommandStreamCandidates {
    private constructor(
        private readonly sources: ReadonlyMap<string, readonly (readonly string[])[]>,
        private readonly qualifiedTypes: ReadonlySet<string>,
        readonly hasByType: boolean
    ) {}

    hasSource(name: string): boolean { return this.sources.has(name); }
    hasPropertyType(name: string): boolean { return this.qualifiedTypes.has(name); }
    hasUniqueStream(source: string, stream: string): boolean {
        const parents = this.sources.get(source);
        return parents?.length === 1 && parents[0].filter(name => name === stream).length === 1;
    }

    // Parse reuse depends on this covering every public candidate query. Preserve declaration
    // and stream multiplicities for hasUniqueStream, but ignore document and stream order.
    get fingerprint(): string {
        const sources = [...this.sources.keys()].sort().map(name => [name,
            this.sources.get(name)!.map(streams => JSON.stringify([...streams].sort())).sort()]);
        return JSON.stringify([sources, [...this.qualifiedTypes].sort(), this.hasByType]);
    }

    static capture(documents: Iterable<readonly SourceLine[]>, placement: PlayPlacement = documentPlacement, languages?: ReadonlySet<string>): CommandStreamCandidates {
        return this.capturePlaced([...documents].map(lines => ({ lines, placement })), languages);
    }

    static capturePlaced(documents: Iterable<{ readonly lines: readonly SourceLine[]; readonly placement: PlayPlacement }>, languages?: ReadonlySet<string>): CommandStreamCandidates {
        return this.fromCaptured([...documents].map(({ lines, placement }) => this.captureDocument(lines, placement, languages)));
    }

    static captureDocument(lines: readonly SourceLine[], placement: PlayPlacement, languages?: ReadonlySet<string>): CapturedStreamCandidates {
        const context = sourceContext(lines, lines[0]?.path, languages);
        context.scope = placement;
        const application = parseApplication(context, lines, placement);
        return {
            types: application.types.map(type => type.name),
            concepts: application.concepts.map(concept => concept.name),
            imports: application.imports.map(imported => imported.qualifiedName),
            sources: (application.eventSources ?? []).map(source => [source.name, source.streams.map(stream => stream.name)]),
        };
    }

    static fromCaptured(documents: Iterable<CapturedStreamCandidates>): CommandStreamCandidates {
        const sources = new Map<string, (readonly string[])[]>();
        const types = new Set<string>();
        const imports = new Set<string>();
        for (const document of documents) {
            for (const type of document.types) types.add(type);
            for (const concept of document.concepts) types.add(concept);
            for (const imported of document.imports) imports.add(imported);
            for (const [source, streams] of document.sources) {
                sources.set(source, [...sources.get(source) ?? [], streams]);
            }
        }
        const qualified = new Set([...imports].filter(name => types.has(name.substring(name.lastIndexOf('.') + 1))));
        return new CommandStreamCandidates(sources, qualified, types.has('by'));
    }
}
