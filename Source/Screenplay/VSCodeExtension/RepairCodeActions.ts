// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as vscode from 'vscode';
import { prepareOccurrenceRename, referenceLocations } from './RepairOccurrences';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { ApplicationIndex } from './ApplicationIndex';
import { diagnosticCodeValue, linkedDiagnosticCode } from './DiagnosticCode';
import { RepairFailure, RepairLaunch, extractInlineEvent } from './RepairClient';
import { renameNameError } from './RepairAdvertisedChoices';
import { describeEventRename } from './EventRenameReport';
import { RepairSession, RepairPreview, SavedVersions, ServerDiagnostic } from './RepairSession';
import { RepairPreviewProvider } from './RepairPreviewProvider';
import { classifyRootDocument, contains, physicalPath } from './RepairDocuments';
import { RepairConnectionOwner } from './RepairConnectionOwner';
import { RepairRootWatch, assertRootIdentity } from './RepairRootWatch';
import { observationFilename } from './RepairObservation';
import { registerVerdicts } from './RegisterVerdicts';
import { registerMigration } from './RegisterMigration';
export { contains } from './RepairDocuments';

const previewCommand = 'screenplay.repair.preview';
const renameCommand = 'screenplay.repair.rename';
const applyCommand = 'screenplay.repair.apply';
const discardCommand = 'screenplay.repair.discard';
const inspectCommand = 'screenplay.repair.inspectState';
const resumeCommand = 'screenplay.repair.resume';
const settingNames = ['enabled', 'executable', 'arguments', 'modelRoot'] as const;

export function userRepairConfiguration(): RepairLaunch {
    const config = vscode.workspace.getConfiguration('screenplay.repairs');
    const values: Record<string, unknown> = {};
    for (const name of settingNames) {
        const setting = config.inspect<unknown>(name);
        if (setting?.workspaceValue !== undefined || setting?.workspaceFolderValue !== undefined || setting?.workspaceLanguageValue !== undefined || setting?.workspaceFolderLanguageValue !== undefined) {
            throw new RepairFailure('ConfigurationRefused', 'Repair settings must be User settings, never workspace or folder overrides.');
        }
        values[name] = setting?.globalValue ?? setting?.defaultValue;
    }
    if (values.enabled !== true) throw new RepairFailure('NotEnabled', 'C# repairs are opt-in. Configure screenplay.repairs in User settings.');
    if (typeof values.executable !== 'string' || !path.isAbsolute(values.executable) || values.executable.includes('\0') ||
        typeof values.modelRoot !== 'string' || !path.isAbsolute(values.modelRoot) || values.modelRoot.includes('\0') ||
        !Array.isArray(values.arguments) || values.arguments.length > 32 || values.arguments.some(arg => typeof arg !== 'string' || arg.length > 4096 || arg.includes('\0'))) {
        throw new RepairFailure('ConfigurationRefused', 'Configure an absolute executable, absolute physical modelRoot, and argument-prefix array.');
    }
    return { executable: values.executable, root: values.modelRoot, arguments: values.arguments };
}

/**
 * A branch switch can replace a binary in the checkout before anyone reviews it. Each component is resolved the way
 * the operating system opens it, because comparing text would miss casing, links that lead outside and '..' after a link.
 */
function reachedThroughWorkspace(executable: string, folders: readonly vscode.WorkspaceFolder[]): boolean {
    const physicalFolders = folders.map(folder => {
        try { return physicalPath(folder.uri.fsPath); }
        catch { return path.resolve(folder.uri.fsPath); } // A disconnected drive cannot hold the executable that was just found.
    });
    // Windows itself collapses '..' before it follows links; POSIX follows the link first.
    for (let current = process.platform === 'win32' ? path.resolve(executable) : executable; ; current = path.dirname(current)) {
        const physical = fs.realpathSync.native(current);
        if (physicalFolders.some(folder => contains(folder, physical))) return true;
        if (current === path.dirname(current)) return false;
    }
}

export function checkRepairEnvironment(launch: RepairLaunch, allowDirtyInspection = false): SavedVersions {
    if (!vscode.workspace.isTrusted) throw new RepairFailure('TrustRequired', 'C# repairs require a trusted workspace.');
    if (vscode.env.uiKind === vscode.UIKind.Web || !(vscode.workspace.workspaceFolders?.length) || vscode.workspace.workspaceFolders.some(folder => folder.uri.scheme !== 'file')) {
        throw new RepairFailure('UnsupportedHost', 'Repairs need a filesystem workspace and native extension host. Remote hosts need their own compatible binary.');
    }
    if (JSON.stringify(userRepairConfiguration()) !== JSON.stringify(launch)) throw new RepairFailure('ConfigurationChanged', 'Repair configuration changed; reconnect and rediscover.');
    try {
        // realpath alone would silently authorize a different root; refuse linked components instead.
        for (let current = path.resolve(launch.root); ; current = path.dirname(current)) {
            if (fs.lstatSync(current).isSymbolicLink()) throw new RepairFailure('RootRefused', 'Choose a physical root without linked path components.');
            if (current === path.dirname(current)) break;
        }
        const root = fs.realpathSync.native(launch.root);
        if (!fs.statSync(root).isDirectory()) throw new RepairFailure('RootRefused', 'The selected root is not a directory.');
        if (!vscode.workspace.workspaceFolders.some(folder => contains(fs.realpathSync.native(folder.uri.fsPath), root))) throw new RepairFailure('RootRefused', 'The chosen model root must be inside this filesystem workspace.');
        fs.accessSync(launch.executable, process.platform === 'win32' ? fs.constants.F_OK : fs.constants.X_OK);
        if (!fs.statSync(launch.executable).isFile()) throw new RepairFailure('ProcessUnavailable', 'Configured executable is not a file.');
        if (reachedThroughWorkspace(launch.executable, vscode.workspace.workspaceFolders)) {
            throw new RepairFailure('ConfigurationRefused', 'Configure a repair executable outside every workspace folder; a branch switch can replace one inside.');
        }
        const versions: Record<string, number> = {};
        for (const document of vscode.workspace.textDocuments) {
            const classification = classifyRootDocument(root, document.uri);
            if (classification.scope === 'ambiguous' && !allowDirtyInspection) throw new RepairFailure('DirtyBuffer', 'Save or close unassociated or unresolved untitled documents yourself before a repair; their root cannot be established.');
            if (classification.scope !== 'root') continue;
            if (document.isDirty && !allowDirtyInspection) throw new RepairFailure('DirtyBuffer', `Save or discard ${document.uri.fsPath} yourself before a C# repair. Nothing is saved automatically.`);
            versions[document.uri.toString()] = document.version;
        }
        return versions;
    } catch (error) {
        if (error instanceof RepairFailure) throw error;
        throw new RepairFailure('ProcessUnavailable', `Check the physical root and user-installed executable on this extension host: ${String(error)}`);
    }
}

export function repairBuffersSynchronized(root: string, preview: RepairPreview): boolean {
    try {
        const physical = (file: string) => fs.existsSync(file) ? fs.realpathSync.native(file) : path.resolve(file);
        const approvedRoot = physical(root);
        const classified = vscode.workspace.textDocuments.map(document => ({ document, classification: classifyRootDocument(approvedRoot, document.uri) }));
        if (classified.some(({ document, classification }) => classification.scope === 'ambiguous' || (classification.scope === 'root' && document.isDirty))) return false;
        const documents = classified.flatMap(({ document, classification }) => classification.scope === 'root' ? [{ document, physical: classification.physical }] : []);
        return preview.files.every(file => {
            const expectedPath = physical(path.join(root, file.path));
            const open = documents.filter(document => path.relative(expectedPath, document.physical) === '');
            return open.every(({ document }) => !document.isDirty && document.getText() === (file.after?.toString('utf8').replace(/^\uFEFF/, '') ?? ''));
        });
    } catch { return false; } // A disappearing or inaccessible buffer is not proof of synchronization.
}

/** Structured failure chain, preserving nested kinds (DiskDrift, IdentityStateDrift, RepairEvidenceDrift). */
export function failureDetail(value: unknown): unknown {
    if (value instanceof RepairFailure) return { failureKind: value.kind, message: value.message, details: value.details instanceof RepairFailure ? failureDetail(value.details) : value.details };
    if (value instanceof Error) return { message: value.message };
    return value;
}

export function registerRepairCodeActions(context: vscode.ExtensionContext, index: ApplicationIndex): void {
    const renameKind = vscode.CodeActionKind.Refactor.append('rename');
    const previews = new RepairPreviewProvider();
    const diagnostics = vscode.languages.createDiagnosticCollection('screenplay-csharp');
    let current: RepairConnectionOwner | undefined;
    let retiring: RepairConnectionOwner | undefined;
    let connectionGeneration = 0;
    let disposed = false;
    const pendingReloads = new Set<() => void>();
    let recovery: { root: string; details: unknown; checkRoot: () => void; inspected?: boolean } | undefined;
    void vscode.commands.executeCommand('setContext', 'screenplay.repair.recoveryRequired', false);
    let pendingReconciliation: { owner: RepairConnectionOwner; synchronized: () => boolean } | undefined;
    // The C# completeness checks borrow this bridge: same configuration, trust, root and process, never a launch of their own.
    const verdicts = registerVerdicts(context, { connect: async () => {
        const owner = await connect(false, true);
        return { root: owner.session.launch.root, call: (tool, args, signal) => { authorize(owner); return owner.session.readTool(tool, args, signal); } };
    } });
    // 'Migrate document' borrows the same bridge: the migration runs in the C# compiler, read-only, against saved files.
    registerMigration(context, { connect: async () => {
        const owner = await connect(false, true);
        return { root: owner.session.launch.root, call: (tool, args) => { authorize(owner); return owner.session.readTool(tool, args); } };
    } });
    const owns = (owner: RepairConnectionOwner) => !disposed && current === owner && !owner.retired && owner.generation === connectionGeneration;
    const authorize = (owner: RepairConnectionOwner) => {
        owner.assertCurrent(disposed ? undefined : current, connectionGeneration);
        owner.rootWatch?.check();
    };
    const applyButton = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Right, 100);
    applyButton.text = '$(check) Apply reviewed repair'; applyButton.command = applyCommand;
    const discardButton = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Right, 99);
    discardButton.text = '$(close) Discard repair'; discardButton.command = discardCommand;
    const clearReview = (cause: string) => {
        if (disposed) return;
        current?.session?.trace(`clearReview:${cause}`, { owns: current ? owns(current) : false, currentGeneration: connectionGeneration });
        previews.clear(); applyButton.hide(); discardButton.hide();
        void vscode.commands.executeCommand('setContext', 'screenplay.repair.reviewPending', false);
    };
    const changed = (cause: string) => { if (!disposed) { diagnostics.clear(); clearReview(cause); } };
    const documentChanged = (document: vscode.TextDocument, source: string, changes?: number, reason?: number) => {
        if (disposed) return;
        const session = current?.session;
        session?.trace(`input:${source}`, { scheme: document.uri.scheme, version: document.version, dirty: document.isDirty, changes, reason, filename: observationFilename(session.launch.root, document.uri.fsPath) });
        if (source !== 'buffer-open' && previews.closed(document.uri)) session?.invalidate(`preview-${source}`);
        else if (session) {
            const classification = classifyRootDocument(session.launch.root, document.uri);
            session.trace(`classified:${source}`, { scope: classification.scope });
            // Opening a saved, clean file grants no new authority: Apply still verifies disk bytes.
            const cleanSavedOpen = source === 'buffer-open' && document.uri.scheme === 'file' && !document.isDirty;
            if (classification.scope === 'ambiguous' || (classification.scope === 'root' && !cleanSavedOpen)) session.invalidate(source);
        }
    };
    const reset = (cause: string) => {
        if (disposed) return;
        ++connectionGeneration;
        const previous = current;
        current = undefined;
        if (previous) {
            if (previous.session?.applyInFlight) retiring = previous;
            previous.retire(cause);
        }
        changed(cause);
        verdicts.clear();
    };
    const report = async (error: unknown, relevant: () => boolean = () => !disposed) => {
        if (!relevant()) return;
        const kind = error instanceof RepairFailure ? error.kind : 'RepairFailed';
        const message = `${kind}: ${error instanceof Error ? error.message : String(error)}`;
        if (!(error instanceof RepairFailure) || error.details === undefined) { await vscode.window.showWarningMessage(message); return; }
        const detail = failureDetail(error.details);
        if (await vscode.window.showWarningMessage(message, 'Inspect conflict details') === 'Inspect conflict details' && relevant()) {
            try { await previews.showFailure(kind, detail, relevant); }
            catch (viewError) { if (relevant()) await vscode.window.showWarningMessage(`Cannot display complete conflict details: ${String(viewError)}`); }
        }
    };
    // A read-only connection (the C# checks) tolerates dirty buffers: a document with unsaved edits simply gets no verdicts.
    const connect = async (reconnect = false, readOnly = false): Promise<RepairConnectionOwner> => {
        if (disposed) throw new RepairFailure('StaleEpoch', 'Repair commands have been disposed.');
        const launch = userRepairConfiguration();
        // A missing/replaced current root must latch watch failure, not merely
        // surface an environment error that leaves the old authority available.
        if (current && !current.failure && JSON.stringify(current.session.launch) === JSON.stringify(launch)) authorize(current);
        if (pendingReconciliation) {
            if (!pendingReconciliation.synchronized()) throw new RepairFailure('ReconciliationRequired', 'Disk repair installed; editor synchronization pending. Reconcile or close and reopen affected clean buffers yourself before another repair. Dirty buffers are never saved or reverted automatically.');
            pendingReconciliation = undefined;
        }
        checkRepairEnvironment(launch, readOnly);
        if (retiring) throw new RepairFailure('ApplyPending', `A dispatched Apply at ${retiring.session.launch.root} is still awaiting its outcome. No replacement proposal is allowed.`);
        if (recovery) throw new RepairFailure('RecoveryRequired', `An apply outcome is uncertain at ${recovery.root}. Inspect workspace-state before another repair.`);
        if (current?.session.applyDispatched) throw new RepairFailure('ApplyPending', 'Wait for the dispatched Apply outcome before another repair connection.');
        if (current?.failure || current?.session.reconnectRequired) {
            if (!reconnect) throw current.failure ?? new RepairFailure('ReconnectRequired', 'Apply was dispatched. Use Screenplay: Discover Saved-File C# Repairs to deliberately reconnect before another repair.');
            reset('explicit-reconnect');
        }
        if (current?.connecting) { const owner = current; await owner.connecting; authorize(owner); return owner; }
        if (current?.session.available) return current;
        if (current) reset('connection-replacement');
        const owner = new RepairConnectionOwner(connectionGeneration);
        current = owner;
        try {
            owner.session = new RepairSession(launch, { check: () => {
                authorize(owner);
                if (pendingReconciliation) {
                    if (!pendingReconciliation.synchronized()) throw new RepairFailure('ReconciliationRequired', 'An earlier disk repair has not synchronized with open buffers. Reconcile or close those buffers yourself before another repair.');
                    pendingReconciliation = undefined;
                }
                return checkRepairEnvironment(launch);
            }, checkRead: () => { authorize(owner); checkRepairEnvironment(launch, true); } }, cause => { if (owns(owner)) changed(cause); }, { owner: owner.id, generation: owner.generation });
            // Notification delivery ACCELERATES invalidation (a delivered event expires the
            // review synchronously); it does not authorize anything. Operations are authorized
            // by the synchronous root-identity and buffer checks here plus the server's pinned
            // Apply validation (source bytes, identity state, attachment evidence), so a
            // platform watcher that stays silent can delay the UX but never permit an unsafe write.
            // Mandatory native watching owns ALL physical root notifications.
            // A second VS Code backend can deliver the SAME write after fresh
            // discovery/preview, spuriously expiring replacement authority. Keep
            // buffer/configuration guards and index watchers; never filter native
            // events or fall back when native root watching is unavailable.
            owner.rootWatch = new RepairRootWatch(launch.root, (event, filename) => {
                owner.session.trace('input:native-root', { event, filename: observationFilename(launch.root, filename), owns: owns(owner), retired: owner.retired, currentGeneration: connectionGeneration });
                if (owns(owner)) owner.session.invalidate('native-root');
            }, (failure, cause) => {
                owner.session.trace(`input:${cause}`, { owns: owns(owner), retired: owner.retired });
                if (!owns(owner)) return;
                owner.failure = failure;
                owner.session.invalidate(cause); // Immediate epoch advance, including own Apply writes.
                owner.disposeWatchers(); // Never close a dispatched transaction here.
            });
            owner.resources.push(owner.rootWatch);
            owner.session.trace('register:native-root-watch');
            owner.connecting = owner.session.initialize().then(() => { authorize(owner); return owner.session; }).finally(() => { owner.connecting = undefined; });
            await owner.connecting;
            authorize(owner);
            return owner;
        } catch (error) {
            if (owns(owner)) {
                // Retain the selected failed owner so explicit reconnect errors are
                // reported against its generation, not suppressed by a cleanup reset.
                owner.failure = error instanceof RepairFailure ? error : new RepairFailure('ProcessUnavailable', String(error));
                owner.disposeWatchers();
                owner.session?.dispose('connection-failure'); // No Apply was dispatched during connection.
            }
            throw error;
        }
    };
    const publish = (owner: RepairConnectionOwner, values: ServerDiagnostic[]) => {
        authorize(owner);
        diagnostics.clear();
        const grouped = new Map<string, vscode.Diagnostic[]>();
        for (const issue of values) {
            if (!issue.location.path) continue; // Unattributed issues appear in review, never guessed onto the active file.
            const uri = vscode.Uri.file(path.join(owner.session.launch.root, issue.location.path));
            const document = vscode.workspace.textDocuments.find(document => document.uri.toString() === uri.toString());
            if (document?.isDirty) continue;
            const line = issue.location.line - 1, column = issue.location.column - 1;
            const range = new vscode.Range(line, column, line, Math.max(column + 1, document && line < document.lineCount ? document.lineAt(line).text.length : column + 1));
            // Keep the local collection untouched, especially for dirty buffers. Avoid equivalent duplicate markers.
            if (vscode.languages.getDiagnostics(uri).some(existing => existing.source !== 'screenplay-csharp' && diagnosticCodeValue(existing.code) === issue.code && existing.range.start.line === line && existing.range.start.character === column && existing.message === issue.message)) continue;
            const marker = new vscode.Diagnostic(range, issue.message, issue.severity === 'Error' ? vscode.DiagnosticSeverity.Error : issue.severity === 'Warning' ? vscode.DiagnosticSeverity.Warning : vscode.DiagnosticSeverity.Information);
            marker.code = linkedDiagnosticCode(issue.code); marker.source = 'screenplay-csharp';
            const key = uri.toString();
            grouped.set(key, [...(grouped.get(key) ?? []), marker]);
        }
        for (const [uri, markers] of grouped) diagnostics.set(vscode.Uri.parse(uri), markers);
    };
    const showReview = async (owner: RepairConnectionOwner, collect: (signal: AbortSignal) => Promise<RepairPreview>, consumer?: AbortSignal) => {
        // The consumer (for example the rename request's cancellation) only bounds collection.
        // Opening the review diffs may cancel it, so after collection only ownership guards the review.
        const guard = () => authorize(owner);
        const preview = await vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: 'Collecting complete C# repair preview', cancellable: true }, async (_progress, cancellation) => {
            const abort = new AbortController();
            const subscription = cancellation.onCancellationRequested(() => { owner.session.trace('input:preview-cancel'); abort.abort(); });
            const cancelConsumer = () => abort.abort();
            consumer?.addEventListener('abort', cancelConsumer, { once: true });
            if (consumer?.aborted) cancelConsumer();
            try { return await collect(abort.signal); } finally {
                subscription.dispose();
                consumer?.removeEventListener('abort', cancelConsumer);
            }
        });
        consumer?.throwIfAborted();
        guard();
        const previewEpoch = owner.session.epoch;
        owner.session.trace('preview:show-begin');
        await previews.show(preview, guard);
        guard();
        owner.session.trace('preview:show-end');
        if (!owns(owner) || owner.session.epoch !== previewEpoch || previews.token !== preview.token) throw new RepairFailure('PreviewExpired', 'Workspace changed during preview.');
        applyButton.show(); discardButton.show();
        await vscode.commands.executeCommand('setContext', 'screenplay.repair.reviewPending', true);
        // Notification dismissal is NOT discard or consent. Persistent title,
        // status-bar and palette commands remain available while navigating.
        void vscode.window.showInformationMessage('All source and identity byte pages are loaded. Review each read-only diff, then use Screenplay: Apply Reviewed C# Repair or Discard C# Repair (also in the status bar). Dismissing this notice keeps the review.');
    };
    const referenceNotices = new Set<string>();
    const occurrenceSelector = { language: 'screenplay', scheme: 'file' };
    const withOccurrenceSignal = async <T>(cancellation: vscode.CancellationToken, run: (signal: AbortSignal) => Promise<T>): Promise<T> => {
        const abort = new AbortController();
        const subscription = cancellation.onCancellationRequested(() => abort.abort());
        if (cancellation.isCancellationRequested) abort.abort();
        try { return await run(abort.signal); } finally { subscription.dispose(); }
    };
    const occurrencesAt = async (document: vscode.TextDocument, position: vscode.Position, signal: AbortSignal, forRename = false) => {
        signal.throwIfAborted();
        const owner = await connect(false, true);
        if (forRename && !owner.session.renameAdvertised) throw new RepairFailure('RenameUnavailable', 'Install a Screenplay C# server that supports reviewed rename.');
        const root = owner.session.launch.root;
        const classified = classifyRootDocument(root, document.uri);
        if (classified.scope !== 'root') throw new RepairFailure('NoDocument', 'Open a saved Screenplay file in the configured C# model root.');
        const file = path.relative(physicalPath(root), classified.physical).split(path.sep).join('/');
        const result = await owner.session.occurrencesAt(file, position.line + 1, position.character + 1, signal);
        authorize(owner);
        signal.throwIfAborted();
        return { owner, root, file, result };
    };
    const reload = async (owner: RepairConnectionOwner, preview: RepairPreview): Promise<void> => {
        // Installation is already verified. Reload/rediscovery failures are not Apply failures.
        if (disposed) return;
        const synchronized = () => repairBuffersSynchronized(owner.session.launch.root, preview);
        const reconciliation = { owner, synchronized };
        pendingReconciliation = reconciliation;
        if (owns(owner) && !synchronized()) await new Promise<void>(resolve => {
            const finish = () => { clearTimeout(timer); listener.dispose(); pendingReloads.delete(finish); resolve(); };
            const listener = vscode.workspace.onDidChangeTextDocument(() => { if (!owns(owner) || synchronized()) finish(); });
            const timer = setTimeout(finish, 5_000);
            pendingReloads.add(finish);
        });
        if (!owns(owner)) return;
        if (!synchronized()) {
            await vscode.window.showWarningMessage('Disk repair installed; editor synchronization pending. An open buffer is dirty or has not reloaded. Your buffer was preserved. Reconcile it with disk, or close and reopen a clean buffer yourself, before another repair.');
            return;
        }
        if (pendingReconciliation === reconciliation) pendingReconciliation = undefined;
        if (owner.failure || owner.session.reconnectRequired) {
            await vscode.window.showInformationMessage('Disk repair installed exactly the reviewed bytes. Use Screenplay: Discover Saved-File C# Repairs to deliberately reconnect before another repair.');
            return;
        }
        try {
            await index.load();
            authorize(owner);
            const discovered = await owner.session.discover();
            publish(owner, discovered.diagnostics);
        } catch (error) {
            if (owns(owner)) await vscode.window.showWarningMessage(`Disk repair installed; subsequent refresh was refused: ${String(error)}`);
        }
    };
    context.subscriptions.push(
        // One idempotent owner tears down BEFORE any of its UI resources. Late
        // callbacks see disposed even when VS Code drains async work afterwards.
        { dispose: () => {
            if (disposed) return;
            disposed = true;
            ++connectionGeneration;
            const previous = current; current = undefined;
            if (previous?.session?.applyInFlight) retiring = previous;
            previous?.retire('extension-teardown');
            for (const finish of [...pendingReloads]) finish();
            previews.dispose(); diagnostics.dispose(); applyButton.dispose(); discardButton.dispose();
        } },
        vscode.workspace.registerFileSystemProvider(RepairPreviewProvider.scheme, previews, { isReadonly: true, isCaseSensitive: true }),
        vscode.workspace.onDidChangeConfiguration(event => { if (event.affectsConfiguration('screenplay.repairs')) { current?.session?.trace('input:root-configuration'); reset('root-configuration'); } }),
        vscode.workspace.onDidChangeWorkspaceFolders(() => { current?.session?.trace('input:workspace-folders'); reset('workspace-folders'); }),
        vscode.workspace.onDidOpenTextDocument(document => documentChanged(document, 'buffer-open')),
        vscode.workspace.onDidChangeTextDocument(event => documentChanged(event.document, 'buffer-change', event.contentChanges.length, event.reason)),
        vscode.workspace.onDidCloseTextDocument(document => documentChanged(document, 'buffer-close')),
        vscode.languages.registerReferenceProvider(occurrenceSelector, {
            provideReferences: (document, position, context, cancellation) => withOccurrenceSignal(cancellation, async signal => {
                const inform = (cause: string, message: string) => {
                    if (disposed || signal.aborted || referenceNotices.has(cause)) return;
                    referenceNotices.add(cause);
                    void vscode.window.showInformationMessage(`Find All References uses the Screenplay C# server on saved files. ${message}`);
                };
                try {
                    const { root, result } = await occurrencesAt(document, position, signal);
                    if (result.rename.available) referenceNotices.clear();
                    if (!result.rename.available) {
                        if (result.target && result.rename.reason) inform(result.rename.reason, result.rename.reason);
                        return undefined;
                    }
                    return referenceLocations(root, result, context.includeDeclaration);
                } catch (error) {
                    if (error instanceof RepairFailure) inform(error.kind, error.message);
                    else if (!signal.aborted) throw error;
                    return undefined;
                }
            }),
        }),
        vscode.languages.registerRenameProvider(occurrenceSelector, {
            prepareRename: (document, position, cancellation) => withOccurrenceSignal(cancellation, async signal => {
                const { file, result } = await occurrencesAt(document, position, signal, true);
                return prepareOccurrenceRename(result, file, position);
            }),
            provideRenameEdits: (document, position, newName, cancellation) => withOccurrenceSignal(cancellation, async signal => {
                let selection;
                try { selection = await occurrencesAt(document, position, signal, true); }
                catch (error) {
                    if (!signal.aborted) void report(error, () => !disposed);
                    return new vscode.WorkspaceEdit();
                }
                const { owner, file, result } = selection;
                const { placeholder } = prepareOccurrenceRename(result, file, position);
                const invalidName = renameNameError(placeholder, newName, result.target?.kind);
                if (invalidName) throw new Error(invalidName);
                try {
                    const token = owner.session.adoptRenameTarget(result);
                    await showReview(owner, progress => owner.session.previewRename(token, newName, progress), signal);
                } catch (error) {
                    if (owns(owner)) { owner.session.discard(); clearReview('preview-refusal'); }
                    if (!signal.aborted) void report(error, () => owns(owner));
                }
                // Only the separate reviewed Apply command can install source or identity edits.
                return new vscode.WorkspaceEdit();
            }),
        }),
        vscode.languages.registerCodeActionsProvider(occurrenceSelector, {
            async provideCodeActions(document, range, actionContext, cancellation) {
                if (actionContext.only && ![vscode.CodeActionKind.QuickFix, vscode.CodeActionKind.RefactorExtract, renameKind].some(kind => actionContext.only?.contains(kind))) return [];
                const abort = new AbortController();
                const cancelled = cancellation.onCancellationRequested(() => { current?.session?.trace('input:provider-cancel'); abort.abort(); });
                try {
                    const owner = await connect();
                    if (!contains(owner.session.launch.root, document.uri.fsPath)) return [];
                    const discovered = await owner.session.discover(abort.signal);
                    publish(owner, discovered.diagnostics);
                    const actions = discovered.choices.filter(choice => path.relative(path.join(owner.session.launch.root, choice.location.path!), document.uri.fsPath) === '' && range.intersection(new vscode.Range(choice.location.line - 1, choice.location.column - 1, choice.location.line - 1, Math.max(choice.location.column, document.lineAt(choice.location.line - 1).text.length)))).flatMap(choice => {
                        const extracting = choice.code === extractInlineEvent;
                        const kind = extracting ? vscode.CodeActionKind.RefactorExtract : vscode.CodeActionKind.QuickFix;
                        if (actionContext.only && !actionContext.only.contains(kind)) return [];
                        const action = new vscode.CodeAction(`${choice.title} — preview C# ${extracting ? 'refactoring' : 'repair'}…`, kind);
                        action.isPreferred = false;
                        action.command = { command: previewCommand, title: action.title, arguments: [choice.token] };
                        return [action];
                    });
                    if (owner.session.renameAdvertised && (!actionContext.only || actionContext.only.contains(renameKind))) {
                        const action = new vscode.CodeAction('Rename declaration — preview C# refactoring…', renameKind);
                        const file = path.relative(owner.session.launch.root, document.uri.fsPath).split(path.sep).join('/');
                        action.command = { command: renameCommand, title: action.title, arguments: [file, owner.id] };
                        actions.push(action);
                    }
                    return actions;
                } catch (error) {
                    // Do not pop dialogs during passive editor lightbulb probes. An explicit refresh command explains refusals.
                    if (!(error instanceof RepairFailure)) throw error;
                    return [];
                } finally { cancelled.dispose(); }
            },
        }, { providedCodeActionKinds: [vscode.CodeActionKind.QuickFix, vscode.CodeActionKind.RefactorExtract, renameKind] }),
        vscode.commands.registerCommand('screenplay.repair.refresh', async () => {
            // connect(true) deliberately resets authority synchronously before its first await.
            // Capture the selected generation AFTER that reset, including failed initialization.
            const connecting = connect(true);
            const generation = connectionGeneration;
            try { const owner = await connecting; const discovered = await owner.session.discover(); publish(owner, discovered.diagnostics); if (!discovered.choices.length) await vscode.window.showInformationMessage('No verified PLAY0166/PLAY0469/PLAY0478/PLAY0516/PLAY0661/PLAY0664 repair is available. C# eligibility and refusals are unchanged.'); } catch (error) { await report(error, () => !disposed && generation === connectionGeneration); }
        }),
        vscode.commands.registerCommand(previewCommand, async (token: unknown) => {
            const owner = current;
            try {
                if (typeof token !== 'string' || !owner) throw new RepairFailure('StaleSelection', 'Select a freshly discovered C# code action.');
                authorize(owner);
                const consentEpoch = owner.session.epoch;
                const consent = await vscode.window.showWarningMessage('This repair canonically formats every touched document. PLAY0478 changes routing and PLAY0469 changes the event contract; neither is cleanup. Review all source and identity changes before applying.', { modal: true }, 'Propose and preview');
                if (consent !== 'Propose and preview') return;
                authorize(owner);
                if (owner.session.epoch !== consentEpoch) throw new RepairFailure('StaleEpoch', 'Workspace changed during formatting consent.');
                await showReview(owner, signal => owner.session.preview(token, signal, true));
            } catch (error) {
                if (owner && owns(owner)) { owner.session.discard(); clearReview('preview-refusal'); }
                await report(error, () => owner ? owns(owner) : !disposed && !current);
            }
        }),
        vscode.commands.registerCommand(renameCommand, async (file: unknown, ownerId: unknown) => {
            const owner = current;
            try {
                if (typeof file !== 'string' || !owner?.session.renameAdvertised || owner.id !== ownerId) throw new RepairFailure('StaleSelection', 'Select a freshly discovered C# rename action.');
                authorize(owner);
                const choices = await owner.session.discoverRenames(file);
                authorize(owner);
                if (!choices.length) { await vscode.window.showInformationMessage('No named declarations were found in this file.'); return; }
                const selected = await vscode.window.showQuickPick(choices.map(choice => ({
                    label: choice.name, description: `${choice.kind.replace(/Syntax$/, '')} · line ${choice.location.line}`, token: choice.token,
                })), { placeHolder: 'Select a declaration to rename' });
                if (!selected) return;
                authorize(owner);
                const expectedName = owner.session.renameName(selected.token);
                const kind = owner.session.renameKind(selected.token);
                const newName = await vscode.window.showInputBox({ prompt: `New name for ${expectedName}`, validateInput: value => renameNameError(expectedName, value, kind) });
                if (newName === undefined) return;
                authorize(owner);
                try { await showReview(owner, signal => owner.session.previewRename(selected.token, newName, signal)); }
                catch (error) {
                    if (owns(owner)) { owner.session.discard(); clearReview('preview-refusal'); }
                    throw error;
                }
            } catch (error) { await report(error, () => owner ? owns(owner) : !disposed && !current); }
        }),
        vscode.commands.registerCommand(discardCommand, (...args: unknown[]) => {
            if (disposed || args.length) return;
            current?.session.discard(); clearReview('explicit-discard');
        }),
        vscode.commands.registerCommand(applyCommand, async (...args: unknown[]) => {
            const owner = current;
            const token = previews.token; // Only connection-local retained authority, never arguments.
            let installed = false, acquired = false;
            try {
                if (!owner || !token || args.length) throw new RepairFailure('UnauthorizedApply', 'Apply requires a retained complete preview. Direct proposal IDs and untrusted arguments are refused.');
                // Even a direct command call holding a token cannot bypass explicit human confirmation.
                authorize(owner);
                if (owner.applyPending) throw new RepairFailure('SessionBusy', 'The reviewed Apply already has an outstanding confirmation or outcome.');
                owner.applyPending = true; acquired = true;
                const eventRename = previews.eventRename;
                const options = { modal: true, ...(eventRename ? { detail: describeEventRename(eventRename) } : {}) };
                if (await vscode.window.showWarningMessage('Install exactly the reviewed source and identity bytes now?', options, 'Apply') !== 'Apply') return;
                authorize(owner);
                const preview = previews.review(token);
                await owner.session.apply(token);
                installed = true;
                if (owns(owner)) clearReview('apply-installed');
                await reload(owner, preview);
            } catch (error) {
                if (!installed && owner?.session.recoveryRequired) {
                    const root = owner.session.launch.root;
                    // Snapshot the approved identity now; it must not depend on watcher lifetime.
                    const identity = owner.rootWatch?.identity;
                    recovery = identity ? { root, details: error, checkRoot: () => assertRootIdentity(root, identity) } : { root, details: error, checkRoot: () => { throw new RepairFailure('RootRefused', 'The uncertain Apply root identity cannot be proved.'); } };
                    if (!disposed) void vscode.commands.executeCommand('setContext', 'screenplay.repair.recoveryRequired', true);
                } else if (owner && owns(owner) && (!owner.applyPending || acquired)) { owner.session.discard(); clearReview('apply-refusal'); }
                if (installed) {
                    if (owner && owns(owner)) await vscode.window.showWarningMessage(`Disk repair installed; editor synchronization pending. Subsequent editor refresh failed: ${String(error)}`);
                } else await report(error, () => owner ? owns(owner) : !disposed && !current);
            } finally {
                if (owner && acquired) {
                    owner.applyPending = false;
                    if (retiring === owner) { retiring = undefined; owner.session.dispose(); }
                }
            }
        }),
        vscode.commands.registerCommand(inspectCommand, async () => {
            let inspector: RepairSession | undefined;
            const generation = connectionGeneration;
            const relevant = () => !disposed && generation === connectionGeneration;
            try {
                const block = recovery;
                const launch = userRepairConfiguration();
                checkRepairEnvironment(launch, true);
                if (block && launch.root !== block.root) throw new RepairFailure('RootRefused', `Choose the uncertain apply root ${block.root} to inspect it.`);
                block?.checkRoot(); // A replacement at the same lexical path is not the uncertain transaction's root.
                if (retiring) throw new RepairFailure('ApplyPending', 'Wait for the dispatched Apply outcome before read-only inspection.');
                const active = current?.session.available && !current.failure && current.session.launch.root === launch.root ? current.session : undefined;
                if (!active) {
                    inspector = new RepairSession(launch, { check: () => checkRepairEnvironment(launch, true) });
                    await inspector.initialize();
                }
                if (!relevant()) return;
                const state = await (active ?? inspector!).inspectState();
                block?.checkRoot();
                if (!relevant() || recovery !== block) return;
                const shown = await previews.showInspection({ state, uncertainApply: block ? failureDetail(block.details) : null, note: 'Inspection does not roll back or authorize retry. Inspect the workspace and follow Documentation/screenplay/mcp/recovery.md, then use Screenplay: Resume repairs after inspection for separate explicit consent.' }, relevant);
                if (shown && relevant() && recovery === block && block) {
                    block.checkRoot();
                    block.inspected = true;
                }
            } catch (error) { await report(error, relevant); } finally { inspector?.dispose(); }
        }),
        vscode.commands.registerCommand(resumeCommand, async (...args: unknown[]) => {
            const block = recovery;
            const generation = connectionGeneration;
            const relevant = () => !disposed && generation === connectionGeneration && recovery === block;
            try {
                if (disposed || args.length || !block) throw new RepairFailure('RecoveryRequired', 'Resume requires an uncertain Apply recovery block.');
                const launch = userRepairConfiguration();
                const check = () => {
                    if (!relevant()) throw new RepairFailure('StaleEpoch', 'Recovery changed during resume consent.');
                    checkRepairEnvironment(launch, true);
                    if (launch.root !== block.root) throw new RepairFailure('RootRefused', `Choose the uncertain apply root ${block.root} before resuming.`);
                    block.checkRoot();
                    if (retiring) throw new RepairFailure('ApplyPending', 'Wait for the dispatched Apply outcome before resuming.');
                    if (!block.inspected) throw new RepairFailure('InspectionRequired', 'Successfully inspect this recovery with Screenplay: Inspect C# Repair Identity and Recovery State before resuming.');
                };
                check();
                const consent = await vscode.window.showWarningMessage("The previous Apply's outcome was uncertain. Confirm that you have inspected the workspace and followed Documentation/screenplay/mcp/recovery.md. Further repairs will start a fresh, revision-checked session; the previous Apply will not be retried and old tokens and reviews will not be reused.", { modal: true }, 'Resume repairs');
                if (consent !== 'Resume repairs') return;
                check();
                reset('explicit-recovery-resume'); // Disposes retained authority; next action connects afresh.
                recovery = undefined;
                void vscode.commands.executeCommand('setContext', 'screenplay.repair.recoveryRequired', false);
            } catch (error) { await report(error, relevant); }
        }),
    );
}
