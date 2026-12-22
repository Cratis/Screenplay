// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import { ensureBuiltInSubLanguages } from '@cratis/screenplay-language';
import { registerCompletions } from './Completions';
import { registerInlineCompletions } from './InlineCompletions';
import { registerSpellCheckerWords } from './SpellChecker';
import { registerResponseTokens } from './ResponseTokens';
import { registerHover } from './Hover';
import { registerInlayHints } from './InlayHints';
import { registerDefinitions } from './Definitions';
import { registerDeclarationSymbols } from './DeclarationSymbols';
import { registerCodeActions } from './CodeActions';
import { registerDiagnostics } from './Diagnostics';
import { registerFileLinks } from './FileLinks';
import { registerFormatting } from './Formatting';
import { registerEventModelBoard } from './EventModelBoard/registerEventModelBoard';
import { ApplicationIndex } from './ApplicationIndex';
import { setLogOutput } from './Log';
import { SymbolStore } from './SymbolStore';
import { registerRepairCodeActions } from './RepairCodeActions';

import { readRepairObservation } from './RepairObservation';

export function activate(context: vscode.ExtensionContext): { readonly repairObservation: { readonly read: typeof readRepairObservation } } {
    ensureBuiltInSubLanguages();
    const output = vscode.window.createOutputChannel('Screenplay');
    setLogOutput(output);
    context.subscriptions.push(output);
    // The .play files of a workspace folder are one application, so a name or an import in one file is
    // checked against all of them.
    // What the files declared is kept between sessions, except while the extension itself is developed: its
    // version does not change when its code does.
    const storage = context.extensionMode === vscode.ExtensionMode.Production ? context.storageUri : undefined;
    const index = new ApplicationIndex(storage === undefined ? undefined : SymbolStore.open(storage.fsPath, String(context.extension.packageJSON.version)));
    context.subscriptions.push(index);
    registerCompletions(context, index);
    registerInlineCompletions(context, index);
    registerHover(context, index);
    registerResponseTokens(context, index);
    registerInlayHints(context, index);
    registerDefinitions(context, index);
    registerDeclarationSymbols(context, index);
    registerDiagnostics(context, index);
    registerCodeActions(context, index);
    registerRepairCodeActions(context, index);
    registerFileLinks(context);
    registerFormatting(context, index);
    registerEventModelBoard(context, index);
    void index.loadInBackground();
    void registerSpellCheckerWords(context);
    return Object.freeze({ repairObservation: Object.freeze({ read: readRepairObservation }) });
}

export function deactivate(): void {
    setLogOutput(undefined);
}
