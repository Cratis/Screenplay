// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { fenceMap, indentOf, withoutComment } from './document-context';

// The `on returned` / `on failed` branch of an `invokes <System>.<Ability>` that encloses the line, if any.
export function abilityBranchAt(lines: string[], lineIndex: number): 'returned' | 'failed' | undefined {
    let indent = indentOf(lines[lineIndex] ?? '');
    const fences = fenceMap(lines);
    const headers: string[] = [];
    for (let index = lineIndex - 1; index >= 0 && indent > 0; index--) {
        if (fences[index]) continue;
        const line = withoutComment(lines[index]);
        if (line.trim().length === 0 || indentOf(line) >= indent) continue;
        headers.push(line.trim());
        indent = indentOf(line);
    }
    const branch = headers.findIndex(header => /^on\s+(?:returned|failed)\s*$/.test(header));
    if (branch < 0 || !/^invokes\s+\w+\.\w+/.test(headers[branch + 1] ?? '')) return undefined;
    return headers[branch].endsWith('returned') ? 'returned' : 'failed';
}
