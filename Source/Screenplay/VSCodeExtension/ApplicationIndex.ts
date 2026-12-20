// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as fs from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';
import { languageId } from '@cratis/screenplay-language';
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
    #loading: Promise<void> = Promise.resolve();
    #generation = 0;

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
            watcher.onDidDelete(uri => this.#remove(uri)),
            vscode.workspace.onDidChangeTextDocument(event => this.#hold(event.document)),
            vscode.workspace.onDidOpenTextDocument(document => this.#hold(document)),
            vscode.workspace.onDidCloseTextDocument(document => this.#refreshFile(document.uri)),
            vscode.workspace.onDidChangeWorkspaceFolders(() => void this.loadInBackground()),
            vscode.workspace.onDidChangeConfiguration(event => {
                if (event.affectsConfiguration('files.exclude')) void this.loadInBackground();
            }),
        );
    }

    // Reads every .play file of every workspace folder into the application it belongs to.
    load(): Promise<void> {
        this.#loading = this.#load(++this.#generation);
        return this.#loading;
    }

    async loadInBackground(): Promise<void> {
        try {
            await this.load();
        } catch (error) {
            logError('Could not load Screenplay applications', error);
            void vscode.window.showWarningMessage('Could not load Screenplay applications. See the Screenplay output for details.');
        }
    }

    // The application rooted in a folder, once the workspace has been read - undefined when no application is
    // rooted there.
    async applicationAt(root: vscode.Uri): Promise<WorkspaceApplication | undefined> {
        let loading: Promise<void>;
        do {
            loading = this.#loading;
            try {
                await loading;
            } catch (error) {
                if (loading === this.#loading) throw error;
            }
        } while (loading !== this.#loading);
        return this.#applications.get(root.fsPath);
    }

    async #load(generation: number): Promise<void> {
        const store = await this.symbols?.catch(() => undefined);
        const applications = new Map<string, WorkspaceApplication>();
        const buffers = new Map<string, vscode.Uri>();
        for (const folder of vscode.workspace.workspaceFolders ?? []) {
            await readFolder(folder, applications, store, buffers);
        }
        // A buffer read into the snapshot may have been closed, its changes discarded, while the load read on; the
        // close was applied to the map being replaced, so the file is read from disk again before publishing.
        while (generation === this.#generation && await rereadClosedBuffers(applications, buffers));
        if (generation !== this.#generation) return;
        replayOpenDocuments(applications);
        this.#applications = applications;
        this.#changed.fire();
        await store?.save();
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
        if (this.#pending !== undefined) clearTimeout(this.#pending);
        this.#subscriptions.forEach(subscription => subscription.dispose());
    }

    #hold(document: vscode.TextDocument): void {
        if (document.languageId !== languageId || isExcluded(document.uri, vscode.workspace.getWorkspaceFolder(document.uri)?.uri.fsPath)) return;
        const file = this.fileOf(document.uri);
        if (file?.application.set(file.path, document.getText())) this.#settle();
    }

    // A file that is not a .play file came or went: the .play files beside it that a `when` exclusion may now
    // leave out, or bring back, are decided again.
    #reevaluateSiblings(uri: vscode.Uri): void {
        const folder = vscode.workspace.getWorkspaceFolder(uri)?.uri.fsPath;
        if (folder === undefined || uri.fsPath.endsWith('.play') || !hasSiblingCondition(folder)) return;
        void (async () => {
            for (const entry of await fs.promises.readdir(path.dirname(uri.fsPath)).catch(() => [])) {
                if (!entry.endsWith('.play')) continue;
                const play = vscode.Uri.file(path.join(path.dirname(uri.fsPath), entry));
                const file = this.fileOf(play);
                if (file !== undefined && isExcluded(play, folder)) {
                    if (file.application.delete(file.path)) this.#settle();
                } else {
                    this.#refreshFile(play);
                }
            }
        })().catch(error => logError(`Could not re-evaluate the files beside ${uri.fsPath}`, error));
    }

    #refreshFile(uri: vscode.Uri): void {
        void this.#readFromDisk(uri).catch(error => logError(`Could not refresh ${uri.fsPath}`, error));
    }

    async #readFromDisk(uri: vscode.Uri): Promise<void> {
        const file = this.fileOf(uri);
        if (file === undefined || !uri.fsPath.endsWith('.play') || isExcluded(uri, vscode.workspace.getWorkspaceFolder(uri)?.uri.fsPath)) return;
        // A new application.play makes its folder an application of its own, so every file is placed again.
        if (path.basename(uri.fsPath) === applicationFileName && !this.#applications.has(path.dirname(uri.fsPath))) {
            await this.loadInBackground();
            return;
        }
        try {
            if (file.application.set(file.path, await textOf(uri))) this.#settle();
        } catch (error) {
            logError(`Could not read ${uri.fsPath}`, error);
            this.#remove(uri);
        }
    }

    #remove(uri: vscode.Uri): void {
        if (path.basename(uri.fsPath) === applicationFileName && this.#applications.has(path.dirname(uri.fsPath))) {
            void this.loadInBackground();
            return;
        }
        const file = this.fileOf(uri);
        if (file?.application.delete(file.path)) this.#settle();
    }

    #settle(): void {
        if (this.#pending !== undefined) clearTimeout(this.#pending);
        this.#pending = setTimeout(() => {
            this.#pending = undefined;
            this.#changed.fire();
        }, settleDelay);
    }
}

async function readFolder(folder: vscode.WorkspaceFolder, applications: Map<string, WorkspaceApplication>, store: SymbolStore | undefined, buffers: Map<string, vscode.Uri>): Promise<void> {
    applications.set(folder.uri.fsPath, new WorkspaceApplication());
    // No exclude argument, so the search applies the user's files.exclude.
    const files = (await vscode.workspace.findFiles(new vscode.RelativePattern(folder, playFiles)))
        .filter(file => !isExcluded(file, folder.uri.fsPath));
    for (const file of files) {
        if (path.basename(file.fsPath) === applicationFileName) applications.set(path.dirname(file.fsPath), new WorkspaceApplication());
    }
    const texts = await Promise.all(files.map(file => textOf(file, buffers)));
    files.forEach((file, index) => {
        const owner = applicationFileOf(file, applications);
        owner?.application.set(owner.path, texts[index], store?.scan);
    });
}

// Reads again from disk every file the snapshot took from a buffer that is no longer open. Says whether any was read.
async function rereadClosedBuffers(applications: Map<string, WorkspaceApplication>, buffers: Map<string, vscode.Uri>): Promise<boolean> {
    const closed = [...buffers].filter(([, uri]) => !isOpen(uri));
    closed.forEach(([key]) => buffers.delete(key));
    for (const [, uri] of closed) {
        const file = applicationFileOf(uri, applications);
        if (file === undefined) continue;
        try {
            // From disk, not textOf: the document may have been reopened with unsaved edits while an earlier file was
            // read, and closed again before the snapshot is published, which would publish the discarded text.
            file.application.set(file.path, await diskTextOf(uri));
        } catch {
            file.application.delete(file.path);
        }
    }
    return closed.length > 0;
}

function isOpen(uri: vscode.Uri): boolean {
    return vscode.workspace.textDocuments.some(document => document.uri.toString() === uri.toString());
}

// An edit accepted while the load was reading is held by the map being replaced, so the latest text of every
// open document the load already read is put into the new one before it is published.
function replayOpenDocuments(applications: Map<string, WorkspaceApplication>): void {
    for (const document of vscode.workspace.textDocuments) {
        if (document.languageId !== languageId) continue;
        const file = applicationFileOf(document.uri, applications);
        if (file?.application.paths.includes(file.path)) file.application.set(file.path, document.getText());
    }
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

// What is open is what counts, saved or not.
// A load passes the buffers it takes text from, so the files read from a buffer are the ones read again from disk
// should the buffer be closed before the snapshot is published.
async function textOf(uri: vscode.Uri, buffers?: Map<string, vscode.Uri>): Promise<string> {
    const open = vscode.workspace.textDocuments.find(document => document.uri.toString() === uri.toString());
    if (open === undefined) return diskTextOf(uri);
    buffers?.set(uri.toString(), uri);
    return open.getText();
}

async function diskTextOf(uri: vscode.Uri): Promise<string> {
    return new TextDecoder().decode(await vscode.workspace.fs.readFile(uri));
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
