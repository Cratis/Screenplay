// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as fs from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';
import { DeclarationHeader, languageId } from '@cratis/screenplay-language';
import { applicationFileName } from './EventModelBoard/ApplicationRoot';
import { matchesFilesExclude } from './FilesExclude';
import { logError } from './Log';
import { SymbolStore } from './SymbolStore';
import { WorkspaceApplication } from './WorkspaceApplication';

// How long edits settle before the files that may depend on them are validated again.
const settleDelay = 300;

const playFiles = '**/*.play';
const allFiles = '**/*';

// A file of an application: the application, the folder it is rooted in and the file's portable path within it.
export interface ApplicationFile {
    readonly application: WorkspaceApplication;
    readonly root: vscode.Uri;
    readonly path: string;
}

// Keeps the .play files of the workspace as applications - what is open and unsaved is what is held - and says
// when any of them changed, once the edits have settled. A folder holding an application.play is the root of
// one application, the same root the event model board uses; .play files under no such folder form one
// application per workspace folder. Files under node_modules, hidden folders (.git, .ai-work and the like) and
// the folders the user excludes with files.exclude are not part of any application.
export class ApplicationIndex implements vscode.Disposable {
    #applications = new Map<string, WorkspaceApplication>();
    readonly #changed = new vscode.EventEmitter<void>();
    readonly #subscriptions: vscode.Disposable[] = [];
    #pending: ReturnType<typeof setTimeout> | undefined;
    #dirty = false;
    #disposed = false;
    #loading: Promise<void> = Promise.resolve();
    #generation = 0;
    #fileVersion = 0;
    readonly #versions = new Map<string, number>();
    #writer: Promise<void> = Promise.resolve();
    #queued = 0;
    #reload: IncomingIndex | undefined;

    readonly onDidChange = this.#changed.event;

    // symbols, when given, holds what an earlier session scanned; a load reads from it and saves what it scanned.
    constructor(readonly symbols?: Promise<SymbolStore | undefined>) {
        const watcher = vscode.workspace.createFileSystemWatcher(playFiles);
        // A sibling that a files.exclude condition names decides whether a .play file is part of the model.
        const siblings = vscode.workspace.createFileSystemWatcher(allFiles);
        this.#subscriptions.push(
            this.#changed,
            watcher,
            siblings,
            siblings.onDidCreate(uri => this.#reevaluateSiblings(uri)),
            siblings.onDidDelete(uri => this.#reevaluateSiblings(uri)),
            watcher.onDidCreate(uri => this.#refreshFile(uri)),
            watcher.onDidChange(uri => this.#refreshFile(uri)),
            watcher.onDidDelete(uri => this.#refreshFile(uri, 'delete')),
            vscode.workspace.onDidChangeTextDocument(event => this.#hold(event.document)),
            vscode.workspace.onDidOpenTextDocument(document => this.#hold(document)),
            vscode.workspace.onDidCloseTextDocument(document => this.#refreshFile(document.uri, 'close')),
            vscode.workspace.onDidChangeWorkspaceFolders(() => void this.loadInBackground()),
            vscode.workspace.onDidChangeConfiguration(event => {
                if (event.affectsConfiguration('files.exclude')) void this.loadInBackground();
            }),
        );
    }

    // Reads every .play file of every workspace folder into the application it belongs to.
    load(): Promise<void> {
        if (this.#disposed) return Promise.resolve();
        this.#loading = new Promise<void>((resolve, reject) => {
            void this.#enqueue(() => this.#startReload(resolve, reject)).then(() => {
                if (this.#disposed) resolve();
            }, reject);
        });
        return this.#loading;
    }

    async loadInBackground(): Promise<void> {
        try {
            await this.load();
        } catch (error) {
            if (this.#disposed) return;
            logError('Could not load Screenplay applications', error);
            void vscode.window.showWarningMessage('Could not load Screenplay applications. See the Screenplay output for details.');
        }
    }

    // The application rooted in a folder, once the workspace has been read - undefined when no application is
    // rooted there.
    async applicationAt(root: vscode.Uri): Promise<WorkspaceApplication | undefined> {
        await this.#whenLoaded();
        return this.#applications.get(root.fsPath);
    }

    async workspaceDeclarations(matches: (name: string) => boolean, token: vscode.CancellationToken): Promise<(DeclarationHeader & { uri: vscode.Uri; path: string })[]> {
        await this.#whenLoaded();
        const declarations = [];
        for (const [folder, application] of this.#applications) {
            if (token.isCancellationRequested) return [];
            const root = vscode.Uri.file(folder);
            for (const declaration of application.findDeclarations(matches)) {
                declarations.push({ ...declaration, uri: vscode.Uri.joinPath(root, declaration.path) });
            }
        }
        return declarations;
    }

    async #whenLoaded(): Promise<void> {
        let loading: Promise<void>;
        do {
            loading = this.#loading;
            try {
                await loading;
            } catch (error) {
                if (loading === this.#loading) throw error;
            }
        } while (loading !== this.#loading);
    }

    // Only these queued turns write the published index or the reload's journal. I/O starts in a turn but does
    // not hold the writer: its completion enters the same queue, behind any events already delivered.
    #enqueue(write: () => void): Promise<void> {
        if (this.#disposed) return Promise.resolve();
        this.#queued++;
        const turn = this.#writer.then(async () => {
            this.#queued--;
            if (this.#disposed) return;
            // A turn that throws must not hold back a reload the queue has otherwise finished.
            try {
                write();
            } catch (error) {
                logError('Could not update Screenplay applications', error);
            } finally {
                if (this.#queued === 0 && !this.#disposed) await this.#publish();
            }
        });
        this.#writer = turn.catch(error => logError('Could not update Screenplay applications', error));
        return turn;
    }

    #startReload(resolve: () => void, reject: (error: unknown) => void): void {
        this.#reload?.resolve();
        this.#cancelNotification();
        const generation = ++this.#generation;
        this.#versions.clear();
        const folders = [...vscode.workspace.workspaceFolders ?? []];
        this.#reload = new IncomingIndex(folders, resolve, reject);
        void this.#listWorkspace(folders, generation);
    }

    async #listWorkspace(folders: readonly vscode.WorkspaceFolder[], generation: number): Promise<void> {
        try {
            // No exclude argument, so the search applies the user's files.exclude.
            const [store, listings] = await Promise.all([
                this.symbols?.catch(() => undefined),
                Promise.all(folders.map(folder => vscode.workspace.findFiles(new vscode.RelativePattern(folder, playFiles)))),
            ]);
            await this.#enqueue(() => {
                const reload = this.#reload;
                if (reload === undefined || generation !== this.#generation) return;
                reload.store = store;
                for (const uri of listings.flat()) {
                    if (excluded(uri)) continue;
                    reload.listing.set(uri.toString(), uri);
                    this.#readListedFile(uri, reload);
                }
                reload.listed = true;
            });
        } catch (error) {
            await this.#enqueue(() => {
                if (generation === this.#generation) this.#failReload(error);
            });
        }
    }

    #readListedFile(uri: vscode.Uri, reload: IncomingIndex): void {
        const key = uri.toString();
        // An event may already have read the file (or confirmed it is gone), or still be reading it.
        if (reload.files.has(key) || reload.waiting.has(key)) return;
        const document = openDocument(uri);
        if (document !== undefined) {
            reload.record(uri, document.getText(), true);
            return;
        }
        reload.waiting.add(key);
        this.#readDisk(uri, text => {
            if (this.#reload !== reload) return;
            reload.waiting.delete(key);
            reload.record(uri, text, false);
        }, error => {
            if (this.#reload !== reload) return;
            reload.waiting.delete(key);
            if (!excluded(uri)) this.#failReload(error);
        });
    }

    #failReload(error: unknown): void {
        const reload = this.#reload;
        this.#reload = undefined;
        reload?.reject(error);
        this.#scheduleNotification();
    }

    async #publish(): Promise<void> {
        const reload = this.#reload;
        if (!reload?.ready) return;
        try {
            this.#applications = reload.build();
        } catch (error) {
            this.#failReload(error);
            return;
        }
        this.#reload = undefined;
        this.#dirty = false;
        // The new index is in place: a listener that throws does not undo the load.
        try {
            this.#changed.fire();
        } catch (error) {
            logError('A Screenplay applications listener failed', error);
        }
        try {
            if (!this.#disposed) await reload.store?.save();
            reload.resolve();
        } catch (error) {
            reload.reject(error);
        }
    }

    // The application a document belongs to and its path in it - undefined outside every workspace folder.
    fileOf(uri: vscode.Uri): ApplicationFile | undefined {
        return applicationFileOf(uri, this.#applications);
    }

    eventDefinitions(uri: vscode.Uri, name: string): vscode.Location[] {
        const file = this.fileOf(uri);
        if (file === undefined) return [];
        return file.application.eventDeclarations(name).map(declaration => new vscode.Location(
            vscode.Uri.joinPath(file.root, declaration.path), new vscode.Position(declaration.line, 0),
        ));
    }

    // Where a name is declared, wherever in the application that is.
    declarations(uri: vscode.Uri, name: string): vscode.Location[] {
        const file = this.fileOf(uri);
        if (file === undefined) return [];
        return file.application.declarationsOf(name).map(declaration => new vscode.Location(
            vscode.Uri.joinPath(file.root, declaration.path), new vscode.Position(declaration.line, declaration.column),
        ));
    }

    dispose(): void {
        if (this.#disposed) return;
        this.#disposed = true;
        this.#generation++;
        this.#reload?.resolve();
        this.#reload = undefined;
        this.#cancelNotification();
        this.#subscriptions.forEach(subscription => subscription.dispose());
    }

    #touch(key: string): number {
        const version = ++this.#fileVersion;
        this.#versions.set(key, version);
        return version;
    }

    #current(generation: number, key: string, version: number | undefined): boolean {
        return !this.#disposed && this.#generation === generation && this.#versions.get(key) === version;
    }

    #hold(document: vscode.TextDocument): void {
        if (document.languageId !== languageId) return;
        void this.#enqueue(() => this.#readChange(document.uri, document));
    }

    #refreshFile(uri: vscode.Uri, change: 'refresh' | 'close' | 'delete' = 'refresh'): void {
        if (!uri.fsPath.endsWith('.play')) return;
        void this.#enqueue(() => this.#readChange(uri, change));
    }

    #readChange(uri: vscode.Uri, change: 'refresh' | 'close' | 'delete' | vscode.TextDocument): void {
        const key = uri.toString();
        this.#touch(key);
        const reload = uri.fsPath.endsWith('.play') ? this.#reload : undefined;
        const finish = (text: string | undefined, buffered = false) => {
            if (this.#disposed) return;
            reload?.waiting.delete(key);
            this.#applyChange(uri, excluded(uri) ? undefined : text, buffered, reload);
        };
        if (change === 'delete' || excluded(uri)) {
            finish(undefined);
            return;
        }
        const open = change === 'refresh' ? openDocument(uri) : change === 'close' ? undefined : change;
        if (open !== undefined) {
            finish(open.getText(), true);
            return;
        }
        if (reload === undefined && this.fileOf(uri) === undefined) return;
        reload?.waiting.add(key);
        this.#readDisk(uri, finish, error => {
            logError(`Could not read ${uri.fsPath}`, error);
            reload?.waiting.delete(key);
            this.#keepOnRefreshFailure(uri, error, reload);
        });
    }

    #readDisk(uri: vscode.Uri, loaded: (text: string | undefined) => void, failed: (error: unknown) => void): void {
        const key = uri.toString();
        const generation = this.#generation;
        const version = this.#versions.get(key);
        const complete = (apply: () => void) => {
            void this.#enqueue(() => {
                if (this.#current(generation, key, version)) apply();
            });
        };
        void diskTextOf(uri).then(text => complete(() => loaded(text)), error => complete(() => failed(error)));
    }

    #keepOnRefreshFailure(uri: vscode.Uri, error: unknown, reload: IncomingIndex | undefined): void {
        if (reload === undefined || this.#reload !== reload || excluded(uri)) return;
        const key = uri.toString();
        const incoming = reload.files.get(key);
        if (incoming !== undefined) {
            // A closed buffer cannot supply the snapshot's text if its disk reread failed.
            if (incoming.buffered) this.#failReload(error);
            return;
        }
        // If the event invalidated an unfinished bulk read, the listed file still needs a bulk result.
        if (reload.listing.has(key)) {
            this.#readListedFile(uri, reload);
            return;
        }
        const file = this.fileOf(uri);
        const text = file?.application.sources.find(source => source.path === file.path)?.source;
        if (text !== undefined) reload.record(uri, text, false);
    }

    #applyChange(uri: vscode.Uri, text: string | undefined, buffered: boolean, reload: IncomingIndex | undefined): void {
        if (reload === this.#reload) reload?.record(uri, text, buffered);
        if (applyToApplications(uri, text, this.#applications)) {
            this.#dirty = true;
            this.#scheduleNotification();
        }
    }

    // A sibling coming or going can change whether files beside it are included. The directory read is also
    // owed before publication, because it discovers .play paths the workspace search could have left out.
    #reevaluateSiblings(uri: vscode.Uri): void {
        const folder = vscode.workspace.getWorkspaceFolder(uri)?.uri.fsPath;
        if (folder === undefined || uri.fsPath.endsWith('.play') || !hasSiblingCondition(folder)) return;
        void this.#enqueue(() => {
            const generation = this.#generation;
            const directory = path.dirname(uri.fsPath);
            const key = `siblings:${directory}`;
            const version = this.#touch(key);
            const reload = this.#reload;
            reload?.waiting.add(key);
            void fs.promises.readdir(directory).catch(() => []).then(entries => this.#enqueue(() => {
                if (!this.#current(generation, key, version)) return;
                reload?.waiting.delete(key);
                for (const entry of entries) {
                    if (entry.endsWith('.play')) this.#readChange(vscode.Uri.file(path.join(directory, entry)), 'refresh');
                }
            }));
        });
    }

    #cancelNotification(): void {
        if (this.#pending !== undefined) clearTimeout(this.#pending);
        this.#pending = undefined;
    }

    #scheduleNotification(): void {
        if (!this.#dirty || this.#reload !== undefined) return;
        this.#cancelNotification();
        const pending = setTimeout(() => {
            void this.#enqueue(() => {
                if (this.#pending !== pending) return;
                this.#pending = undefined;
                this.#dirty = false;
                this.#changed.fire();
            });
        }, settleDelay);
        this.#pending = pending;
    }
}

// The journal and the bulk scan reconcile into the same flat list. Only the latest pending read for each
// file counts toward readiness, and ownership is assigned once, after all marker changes are known.
class IncomingIndex {
    readonly listing = new Map<string, vscode.Uri>();
    readonly files = new Map<string, { uri: vscode.Uri; text: string | undefined; buffered: boolean }>();
    readonly waiting = new Set<string>();
    store?: SymbolStore;
    listed = false;

    constructor(readonly folders: readonly vscode.WorkspaceFolder[], readonly resolve: () => void, readonly reject: (error: unknown) => void) {}

    get ready(): boolean {
        return this.listed && this.waiting.size === 0;
    }

    record(uri: vscode.Uri, text: string | undefined, buffered: boolean): void {
        const accepted = text !== undefined && !excluded(uri) ? text : undefined;
        this.files.set(uri.toString(), { uri, text: accepted, buffered: accepted !== undefined && buffered });
    }

    build(): Map<string, WorkspaceApplication> {
        const applications = new Map(this.folders.map(folder => [folder.uri.fsPath, new WorkspaceApplication()]));
        const keys = new Set([...this.listing.keys(), ...this.files.keys()]);
        const files = [...keys].flatMap(key => {
            const file = this.files.get(key);
            return file?.text === undefined || excluded(file.uri) ? [] : [{ uri: file.uri, text: file.text }];
        });
        for (const { uri } of files) {
            if (path.basename(uri.fsPath) === applicationFileName && applicationFileOf(uri, applications) !== undefined) {
                applications.set(path.dirname(uri.fsPath), new WorkspaceApplication());
            }
        }
        for (const { uri, text } of files) {
            const file = applicationFileOf(uri, applications);
            file?.application.set(file.path, text, this.store?.scan);
        }
        return applications;
    }
}

// Ownership changes are local to the marker's parent application and its new or former application. Moving
// the known files here avoids restarting a reload from a replay, and a missing or excluded marker never owns files.
function applyToApplications(uri: vscode.Uri, text: string | undefined, applications: Map<string, WorkspaceApplication>): boolean {
    const file = applicationFileOf(uri, applications);
    if (file === undefined) return false;
    const root = path.dirname(uri.fsPath);
    const nestedMarker = path.basename(uri.fsPath) === applicationFileName && root !== vscode.workspace.getWorkspaceFolder(uri)?.uri.fsPath;
    if (!nestedMarker) return text === undefined ? file.application.delete(file.path) : file.application.set(file.path, text);
    if (text !== undefined && file.root.fsPath !== root) {
        const nested = new WorkspaceApplication();
        moveFiles(file, { application: nested, root: vscode.Uri.file(root) });
        nested.set(applicationFileName, text);
        applications.set(root, nested);
        return true;
    }
    if (text === undefined && file.root.fsPath === root) {
        applications.delete(root);
        file.application.delete(file.path);
        const parent = applicationFileOf(uri, applications);
        if (parent !== undefined) moveFiles(file, parent);
        return true;
    }
    return text === undefined ? file.application.delete(file.path) : file.application.set(file.path, text);
}

function moveFiles(from: Pick<ApplicationFile, 'application' | 'root'>, to: Pick<ApplicationFile, 'application' | 'root'>): void {
    for (const { path: file, source } of from.application.sources) {
        const uri = vscode.Uri.file(path.join(from.root.fsPath, file));
        if (!isWithin(uri.fsPath, to.root.fsPath)) continue;
        from.application.delete(file);
        if (!excluded(uri)) to.application.set(relativePath(to.root.fsPath, uri.fsPath), source);
    }
}

function excluded(uri: vscode.Uri): boolean {
    return isExcluded(uri, vscode.workspace.getWorkspaceFolder(uri)?.uri.fsPath);
}

// A failed read is not a deletion unless the editor or the filesystem confirms it is missing.
function ignoreMissing(error: unknown): undefined {
    const code = (error as { code?: unknown } | null)?.code;
    if (code === 'FileNotFound' || code === 'ENOENT') return undefined;
    throw error;
}

function applicationFileOf(uri: vscode.Uri, applications: ReadonlyMap<string, WorkspaceApplication>): ApplicationFile | undefined {
    const folder = uri.scheme === 'file' ? vscode.workspace.getWorkspaceFolder(uri) : undefined;
    if (folder === undefined) return undefined;
    for (let root = path.dirname(uri.fsPath); root !== folder.uri.fsPath && isWithin(root, folder.uri.fsPath); root = path.dirname(root)) {
        const application = applications.get(root);
        if (application !== undefined) return { application, root: vscode.Uri.file(root), path: relativePath(root, uri.fsPath) };
    }
    const application = applications.get(folder.uri.fsPath);
    return application === undefined ? undefined : { application, root: folder.uri, path: relativePath(folder.uri.fsPath, uri.fsPath) };
}

// What is open is what counts, saved or not. Closing a buffer issues a new version and reads disk instead.
function openDocument(uri: vscode.Uri): vscode.TextDocument | undefined {
    return vscode.workspace.textDocuments.find(document => document.uri.toString() === uri.toString());
}

async function diskTextOf(uri: vscode.Uri): Promise<string | undefined> {
    try {
        return new TextDecoder().decode(await vscode.workspace.fs.readFile(uri));
    } catch (error) {
        return ignoreMissing(error);
    }
}

function isWithin(folder: string, container: string): boolean {
    const relative = path.relative(container, folder);
    return relative !== '' && !relative.startsWith('..') && !path.isAbsolute(relative);
}

function relativePath(folder: string, file: string): string {
    return path.relative(folder, file).split(path.sep).join('/');
}

function hasSiblingCondition(folder: string): boolean {
    const exclude = vscode.workspace.getConfiguration('files', vscode.Uri.file(folder)).get<Record<string, unknown>>('exclude');
    return Object.values(exclude ?? {}).some(value => typeof value === 'object' && value !== null);
}

// Left out of every application: dependencies and hidden folders such as .git or an agent's scratch .ai-work,
// whose copies of a model would otherwise be compiled as part of it, and what the workspace folder excludes
// with files.exclude. The watcher sees every .play file and documents open anywhere, so the same rule keeps
// them out when they change or open.
export function isExcluded(uri: vscode.Uri, folder: string | undefined): boolean {
    const relative = folder === undefined ? uri.fsPath : path.relative(folder, uri.fsPath);
    const segments = relative.split(/[\\/]/).slice(0, -1);
    if (segments.some(segment => segment === 'node_modules' || segment.startsWith('.'))) return true;
    if (folder === undefined) return false;
    const exclude = vscode.workspace.getConfiguration('files', vscode.Uri.file(folder)).get<Record<string, unknown>>('exclude');
    return matchesFilesExclude(relative.split(path.sep).join('/'), exclude, sibling => fs.existsSync(path.join(folder, sibling)));
}
