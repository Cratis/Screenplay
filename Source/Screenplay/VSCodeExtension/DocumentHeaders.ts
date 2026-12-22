// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DeclarationHeader, declarationHeaders } from '@cratis/screenplay-language';
import type { TextDocument } from 'vscode';

// Untitled, excluded and standalone documents are not maintained by the application index.
const standalone = new WeakMap<TextDocument, { version: number; headers: readonly DeclarationHeader[] }>();

export function documentHeaders(document: TextDocument, lines: readonly string[]): readonly DeclarationHeader[] {
    const cached = standalone.get(document);
    if (cached && cached.version === document.version) return cached.headers;
    const headers = declarationHeaders(lines);
    standalone.set(document, { version: document.version, headers });
    return headers;
}
