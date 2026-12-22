// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { vi } from 'vitest';
import type * as vscode from 'vscode';
import type { Emitter } from '../../vscode.stub';

export const host = {
    disk: new Map<string, string>(),
    exclude: {} as Record<string, boolean>,
    readFile: vi.fn<(uri: vscode.Uri) => Promise<Uint8Array>>(),
    findFiles: vi.fn<() => Promise<vscode.Uri[]>>(),
    created: undefined as unknown as Emitter,
    changed: undefined as unknown as Emitter,
};
