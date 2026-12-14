// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { VisualizedModel } from './VisualizedModel';

// An unchanged answer has nothing to draw. Errors and other answers without documents are reported
// in the words the server used rather than drawn as an empty board.
export function toVisualizedModel(result: { isError?: boolean; structuredContent?: unknown; content?: unknown }): VisualizedModel | Error | undefined {
    const structured = result.structuredContent as (Partial<VisualizedModel> & { unchanged?: boolean }) | undefined;
    if (!result.isError && structured?.unchanged === true) {
        return undefined;
    }
    if (result.isError || typeof structured?.application !== 'string' || !Array.isArray(structured.documents)) {
        return new Error(textOf(result.content) ?? 'The server sent nothing the board can draw.');
    }
    return structured as VisualizedModel;
}

function textOf(content: unknown): string | undefined {
    if (!Array.isArray(content)) {
        return undefined;
    }
    const texts = content.filter(block => block?.type === 'text' && typeof block.text === 'string').map(block => block.text as string);
    return texts.length === 0 ? undefined : texts.join('\n');
}
