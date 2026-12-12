// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CapturedStreamCandidates } from '../Parsing/CapturedStreamCandidates';
import { parseForAuthoring } from '../ScreenplayCompiler';
import { PlacedPlayDocument } from './PlayDocumentSource';

// Reused parses share syntax and locations with every assembly that uses them. Callers must
// leave shared nodes unchanged, or evict the cached result before remapping its locations.
export interface PlacedDocumentReuse {
    captured(document: PlacedPlayDocument, languages: ReadonlySet<string> | undefined, capture: () => CapturedStreamCandidates): CapturedStreamCandidates;
    parsed(document: PlacedPlayDocument, fingerprint: string, languages: ReadonlySet<string> | undefined, parse: () => ReturnType<typeof parseForAuthoring>): ReturnType<typeof parseForAuthoring>;
}
