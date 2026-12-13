// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import { DiagnosticCodes, findQuickFixes, isQuickFixDiagnostic, prepareQuickFixes, QuickFix } from '@cratis/screenplay-compiler';
import { languageId } from '@cratis/screenplay-language';
import { ApplicationFile, ApplicationIndex } from './ApplicationIndex';

const applyCommand = 'screenplay.applyQuickFix';
const migrateOptional = vscode.CodeActionKind.Source.append('screenplay.migrateOptional');
const migrateCompliance = vscode.CodeActionKind.Source.append('screenplay.migrateCompliance');
// These repairs read declarations that can live in other files of the application (the event producer, the design system and its themes),
// which a single buffer cannot prove: they are only offered when the application is one file.
const needsWholeApplication = (code: string) => code === DiagnosticCodes.EventFromLaterSlice || code === DiagnosticCodes.DeprecatedAppearanceMember;
const migrationKind = (code: string) => code === DiagnosticCodes.LegacyComplianceMarker ? migrateCompliance : migrateOptional;

function choiceOptions(file: ApplicationFile | undefined, text: string) {
    return file === undefined ? {} : {
        path: file.path,
        documents: new Map(file.application.sources.map(source => [source.path, source.source])).set(file.path, text),
    };
}

interface PendingQuickFix {
    readonly uri: vscode.Uri;
    readonly version: number;
    readonly fix: QuickFix;
}

export function registerCodeActions(context: vscode.ExtensionContext, index: ApplicationIndex): void {
    const cache = new WeakMap<vscode.TextDocument, { version: number; placement: string; fixes: ReturnType<typeof prepareQuickFixes> }>();
    context.subscriptions.push(vscode.languages.registerCodeActionsProvider(languageId, {
        provideCodeActions(document, range, request, token) {
            const migrationRequested = [migrateOptional, migrateCompliance].some(kind => request.only?.contains(kind) === true);
            const migrationOnly = migrationRequested && !request.only?.contains(vscode.CodeActionKind.QuickFix);
            if (request.only !== undefined && !migrationRequested && !request.only.contains(vscode.CodeActionKind.QuickFix)) return [];
            const diagnostics = request.diagnostics.filter(diagnostic => {
                const code = typeof diagnostic.code === 'object' ? diagnostic.code.value : diagnostic.code;
                return isQuickFixDiagnostic(code) && diagnostic.range.intersection(range) !== undefined;
            });
            if (token.isCancellationRequested || (!migrationRequested && diagnostics.length === 0)) return [];
            const file = index.fileOf(document.uri);
            const placement = file?.application.placementOf(file.path);
            const placementKey = JSON.stringify(placement);
            const version = document.version;
            let analysis = cache.get(document);
            if (analysis?.version !== version || analysis.placement !== placementKey) {
                analysis = { version, placement: placementKey, fixes: prepareQuickFixes(document.getText(), { placement }) };
                cache.set(document, analysis);
            }
            const requests = diagnostics.map(diagnostic => ({
                line: diagnostic.range.start.line + 1,
                diagnosticCode: String(typeof diagnostic.code === 'object' ? diagnostic.code.value : diagnostic.code),
            }));
            const choiceRequests = requests.filter(request => request.diagnosticCode === DiagnosticCodes.ConflictingInputChoice);
            const choiceFixes = migrationOnly || choiceRequests.length === 0 ? []
                : prepareQuickFixes(document.getText(), choiceOptions(file, document.getText()))(choiceRequests);
            const otherRequests = requests.filter(request => request.diagnosticCode !== DiagnosticCodes.ConflictingInputChoice);
            const otherFixes = migrationOnly || otherRequests.length === 0 ? [] : analysis.fixes(otherRequests);
            const occurrences = [...choiceFixes, ...otherFixes].filter(fix => fix.scope === 'occurrence' &&
                (!needsWholeApplication(fix.diagnosticCode) || file === undefined || file.application.paths.length === 1));
            const requested = [...occurrences, ...(request.only === undefined || migrationRequested ? [DiagnosticCodes.LegacyOptionalSuffix, DiagnosticCodes.LegacyComplianceMarker].flatMap(code => analysis.fixes(undefined, code)) : [])];
            const fixes = requested.filter(fix => request.only === undefined || request.only.contains(fix.scope === 'document' ? migrationKind(fix.diagnosticCode) : vscode.CodeActionKind.QuickFix));
            if (token.isCancellationRequested || document.version !== version) return [];
            return fixes.map(fix => {
                const action = new vscode.CodeAction(fix.title, fix.scope === 'document' ? migrationKind(fix.diagnosticCode) : vscode.CodeActionKind.QuickFix);
                action.isPreferred = fix.scope === 'occurrence' && fix.diagnosticCode !== DiagnosticCodes.ConflictingInputChoice;
                action.command = { command: applyCommand, title: fix.title, arguments: [{ uri: document.uri, version, fix } satisfies PendingQuickFix] };
                return action;
            });
        },
    }, { providedCodeActionKinds: [vscode.CodeActionKind.QuickFix, migrateOptional, migrateCompliance] }));

    // An explicit action is the only write boundary. Never apply offsets from an older dirty buffer.
    context.subscriptions.push(vscode.commands.registerCommand(applyCommand, async (pending: PendingQuickFix) => {
        const document = vscode.workspace.textDocuments.find(document => document.uri.toString() === pending.uri.toString());
        if (document === undefined || document.version !== pending.version) {
            void vscode.window.showWarningMessage('The document changed. Request the quick fix again.');
            return false;
        }
        const file = index.fileOf(document.uri);
        if (needsWholeApplication(pending.fix.diagnosticCode) && file !== undefined && file.application.paths.length > 1) return false;
        const first = pending.fix.edits[0];
        if (first === undefined) return false;
        const options = pending.fix.diagnosticCode === DiagnosticCodes.ConflictingInputChoice ? choiceOptions(file, document.getText()) : { placement: file?.application.placementOf(file.path) };
        const verified = findQuickFixes(document.getText(), { ...options, line: pending.fix.line ?? document.positionAt(first.start).line + 1, diagnosticCode: pending.fix.diagnosticCode })
            .find(fix => fix.scope === pending.fix.scope && fix.diagnosticCode === pending.fix.diagnosticCode && JSON.stringify(fix.edits) === JSON.stringify(pending.fix.edits));
        if (verified === undefined) return false;
        const edit = new vscode.WorkspaceEdit();
        for (const change of verified.edits) {
            edit.replace(document.uri, new vscode.Range(document.positionAt(change.start), document.positionAt(change.start + change.length)), change.text);
        }
        return vscode.workspace.applyEdit(edit);
    }));
}
