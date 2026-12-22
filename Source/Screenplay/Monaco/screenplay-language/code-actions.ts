// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { editor, IRange, languages } from 'monaco-editor';
import { DiagnosticCodes, isQuickFixDiagnostic, prepareQuickFixes, suggestAgents, type QuickFix, type QuickFixEdit } from '@cratis/screenplay-compiler';

const migrateOptional = 'source.screenplay.migrateOptional';
const migrateCompliance = 'source.screenplay.migrateCompliance';
const migrationKind = (code: string) => code === DiagnosticCodes.LegacyComplianceMarker ? migrateCompliance : migrateOptional;
const containsKind = (requested: string, kind: string) => requested === '' || requested === kind || kind.startsWith(`${requested}.`);

function intersects(left: IRange, right: IRange): boolean {
    return (left.startLineNumber < right.endLineNumber || (left.startLineNumber === right.endLineNumber && left.startColumn <= right.endColumn)) &&
        (right.startLineNumber < left.endLineNumber || (right.startLineNumber === left.endLineNumber && right.startColumn <= left.endColumn));
}

const invokeCodeActions: languages.CodeActionTriggerType = 1; // Invoke; keep Monaco a type-only dependency.

function versionedEdit(document: editor.ITextModel, versionId: number, edit: QuickFixEdit): languages.IWorkspaceTextEdit {
    const start = document.getPositionAt(edit.start);
    const end = document.getPositionAt(edit.start + edit.length);
    return { resource: document.uri, versionId, textEdit: {
        range: { startLineNumber: start.lineNumber, startColumn: start.column, endLineNumber: end.lineNumber, endColumn: end.column },
        text: edit.text,
    } };
}

// The compiler owns recipes and verification. The adapter only translates verified offsets and pins
// edits to the analyzed buffer version, so future fixes need no editor-specific parsing or .NET bridge.
export function createCodeActionProvider(placement?: readonly string[], applicationModels?: () => ReadonlyMap<string, editor.ITextModel>): languages.CodeActionProvider {
    const cache = new WeakMap<editor.ITextModel, { version: number; placement: string; fixes: ReturnType<typeof prepareQuickFixes> }>();
    return {
        provideCodeActions(model, range, context, token) {
            const migrationRequested = context.only !== undefined && [migrateOptional, migrateCompliance].some(kind => containsKind(context.only!, kind));
            const migrationOnly = context.only !== undefined && migrationRequested && !containsKind(context.only, 'quickfix');
            if (token.isCancellationRequested || (context.only !== undefined && !migrationRequested && !containsKind(context.only, 'quickfix'))) return { actions: [], dispose() {} };
            const diagnostics = context.markers.filter(marker => {
                const code = typeof marker.code === 'object' ? marker.code.value : marker.code;
                return isQuickFixDiagnostic(code) && intersects(marker, range);
            });
            const repairsRequested = migrationRequested || diagnostics.length > 0;
            const agentsRequested = !migrationOnly && range.startLineNumber === 1 && context.trigger === invokeCodeActions;
            if (!repairsRequested && !agentsRequested) return { actions: [], dispose() {} };
            const version = model.getVersionId();
            const models = applicationModels?.();
            const path = models === undefined ? undefined : [...models].find(([, document]) => document === model)?.[0];
            if (models !== undefined && path === undefined) return { actions: [], dispose() {} };
            const versions = new Map([...(models?.values() ?? [model])].map(document => [document, document.getVersionId()]));
            const options = () => ({ placement, path, documents: models === undefined ? undefined : new Map([...models].map(([path, document]) => [path, document.getValue()])) });
            const agents = agentsRequested ? suggestAgents(model.getValue(), options()) : undefined;
            let fixes: QuickFix[] = [];
            if (repairsRequested) {
                const placementKey = JSON.stringify([placement, models === undefined ? undefined : [...models].map(([path, document]) => [path, document.uri.toString(), versions.get(document)])]);
                let analysis = cache.get(model);
                if (analysis?.version !== version || analysis.placement !== placementKey) {
                    analysis = { version, placement: placementKey, fixes: prepareQuickFixes(model.getValue(), options()) };
                    cache.set(model, analysis);
                }
                const occurrences = migrationOnly ? [] : analysis.fixes(diagnostics.map(diagnostic => ({
                    line: diagnostic.startLineNumber,
                    diagnosticCode: String(typeof diagnostic.code === 'object' ? diagnostic.code.value : diagnostic.code),
                }))).filter(fix => fix.scope === 'occurrence');
                const requested = [...occurrences, ...(context.only === undefined || migrationRequested ? [DiagnosticCodes.LegacyOptionalSuffix, DiagnosticCodes.LegacyComplianceMarker].flatMap(code => analysis.fixes(undefined, code)) : [])];
                fixes = requested.filter(fix => context.only === undefined || containsKind(context.only, fix.scope === 'document' ? migrationKind(fix.diagnosticCode) : 'quickfix'));
            }
            if (token.isCancellationRequested || [...versions].some(([document, version]) => document.getVersionId() !== version)) return { actions: [], dispose() {} };
            const supported = fixes.filter(fix => fix.edits.every(edit => edit.path === undefined || models?.has(edit.path)));
            const actions: languages.CodeAction[] = supported.map(fix => ({
                title: fix.title,
                kind: fix.scope === 'document' ? migrationKind(fix.diagnosticCode) : 'quickfix',
                isPreferred: fix.scope === 'occurrence' && fix.diagnosticCode !== DiagnosticCodes.ConflictingInputChoice,
                edit: { edits: fix.edits.map(edit => {
                    const document = edit.path === undefined ? model : models!.get(edit.path)!;
                    return versionedEdit(document, versions.get(document)!, edit);
                }).concat(models === undefined || ![DiagnosticCodes.EventFromLaterSlice, DiagnosticCodes.DeprecatedAppearanceMember, DiagnosticCodes.ConflictingInputChoice].some(code => code === fix.diagnosticCode) ? [] : [...models].filter(([path, document]) => !fix.edits.some(edit => edit.path === path || (edit.path === undefined && document === model))).map(([, document]) => ({
                    // A sibling change can invalidate an application-wide proof. Empty edits pin every
                    // analyzed model, including those whose source is not changed by the repair.
                    resource: document.uri, versionId: versions.get(document)!, textEdit: { range: { startLineNumber: 1, startColumn: 1, endLineNumber: 1, endColumn: 1 }, text: '' },
                }))) },
            }));
            if (agents !== undefined) actions.push({
                title: agents.title,
                kind: 'quickfix',
                edit: { edits: [versionedEdit(model, version, agents.edit), ...[...versions]
                    .filter(([document]) => document !== model)
                    .map(([document, version]) => versionedEdit(document, version, { start: 0, length: 0, text: '' }))] },
            });
            return { actions, dispose() {} };
        },
    };
}
