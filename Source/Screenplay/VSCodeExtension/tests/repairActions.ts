// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type * as vscode from 'vscode';

/**
 * Drops the editor's own quick fixes, which edit only the open buffer and carry no repair authority.
 * Everything else is kept, so an unexpected action still fails a refusal check.
 */
export function withoutEditorQuickFixes(actions: readonly vscode.CodeAction[]): vscode.CodeAction[] {
    return actions.filter(action => action.command?.command !== 'screenplay.applyQuickFix');
}
