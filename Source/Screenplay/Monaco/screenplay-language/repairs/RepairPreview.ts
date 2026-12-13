// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { RepairChoice } from './RepairChoice';

/** Complete read-only review from the server, not an edit to the browser buffer. */
export interface RepairPreview {
    readonly choice: RepairChoice;
    readonly files: readonly {
        readonly beforePath: string | null;
        readonly afterPath: string | null;
        readonly before: string | null;
        readonly after: string | null;
    }[];
    readonly authoringDiagnostics: readonly unknown[];
    readonly executableDiagnostics: readonly unknown[];
    readonly executableReady: boolean;
    readonly droppedComments: readonly unknown[];
}
