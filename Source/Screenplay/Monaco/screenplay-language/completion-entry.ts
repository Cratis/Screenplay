// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CompletionEntry } from './completion-items';

export function completionEntry(label: string, documentation: string, insertText = label): CompletionEntry {
    return { label, insertText, documentation };
}
