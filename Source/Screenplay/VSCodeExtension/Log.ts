// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type * as vscode from 'vscode';

let sink: Pick<vscode.OutputChannel, 'appendLine'> | undefined;

export function setLogOutput(output: typeof sink): void {
    sink = output;
}

export function logError(operation: string, error: unknown): void {
    sink?.appendLine(`${operation}: ${error instanceof Error ? error.message : String(error)}`);
}
