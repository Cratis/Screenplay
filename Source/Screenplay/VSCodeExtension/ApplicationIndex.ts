// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as path from 'node:path';
import * as vscode from 'vscode';
import { languageId } from '@cratis/screenplay-language';
import { applicationFileName } from './EventModelBoard/ApplicationRoot';
import { SymbolStore } from './SymbolStore';
import { WorkspaceApplication } from './WorkspaceApplication';

// How long edits settle before the files that may depend on them are validated again.
const settleDelay = 300;

const playFiles = '**/*.play';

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
    readonly #applications = new Map<string, WorkspaceApplication>();
    readonly #changed = new vscode.EventEmitter<void>();
    readonly #subscriptions: vscode.Disposable[] = [];
    #pending: ReturnType<typeof setTimeout> | undefined;
    #loading: Promise<void> = Promise.resolve();

    readonly onDidChange = this.#changed.event;

    // symbols, when given, holds what an earlier session scanned; a load reads from it and saves what it scanned.
    constructor(readonly symbols?: Promise<SymbolStore | undefined>) {
        const watcher = vscode.workspace.createFileSystemWatcher(playFiles);
        this.#subscriptions.push(
            this.#changed,
            watcher,
            watcher.onDidCreate(uri => this.#readFromDisk(uri)),
            watcher.onDidChange(uri => this.#readFromDisk(uri)),
            watcher.onDidDelete(uri => this.#remove(uri)),
            vscode.workspace.onDidChangeTextDocument(event => this.#hold(event.document)),
            vscode.workspace.onDidOpenTextDocument(document => this.#hold(document)),
            vscode.workspace.onDidCloseTextDocument(document => this.#readFromDisk(document.uri)),
            vscode.workspace.onDidChangeWorkspaceFolders(() => void this.load()),
        );
    }

    // Reads every .play file of every workspace folder into the application it belongs to.
    load(): Promise<void> {
        this.#loading = this.#load();
        return this.#loading;
    }

    // The application rooted in a folder, once the workspace has been read - undefined when no application is
    // rooted there.
    async applicationAt(root: vscode.Uri): Promise<WorkspaceApplication | undefined> {
        await this.#loading;
        return this.#applications.get(root.fsPath);
    }

    async #load(): Promise<void> {
        const store = await this.symbols?.catch(() => undefined);
        this.#applications.clear();
        for (const folder of vscode.workspace.workspaceFolders ?? []) {
            this.#applications.set(folder.uri.fsPath, new WorkspaceApplication());
            // No exclude argument, so the search applies the user's files.exclude.
            const files = (await vscode.workspace.findFiles(new vscode.RelativePattern(folder, playFiles)))
                .filter(file => !isExcluded(file, folder.uri.fsPath));
            for (const file of files) {
                if (path.basename(file.fsPath) === applicationFileName) this.#applications.set(path.dirname(file.fsPath), new WorkspaceApplication());
            }
            const texts = await Promise.all(files.map(file => textOf(file)));
            files.forEach((file, index) => {
                const owner = this.fileOf(file);
                owner?.application.set(owner.path, texts[index], store?.scan);
            });
        }
        this.#changed.fire();
        await store?.save();
    }

    // The application a document belongs to and its path in it - undefined outside every workspace folder.
    fileOf(uri: vscode.Uri): ApplicationFile | undefined {
        const folder = uri.scheme === 'file' ? vscode.workspace.getWorkspaceFolder(uri) : undefined;
        if (folder === undefined) return undefined;
        for (let root = path.dirname(uri.fsPath); root !== folder.uri.fsPath && isWithin(root, folder.uri.fsPath); root = path.dirname(root)) {
            const application = this.#applications.get(root);
            if (application !== undefined) return { application, root: vscode.Uri.file(root), path: relativePath(root, uri.fsPath) };
        }
        const application = this.#applications.get(folder.uri.fsPath);
        return application === undefined ? undefined : { application, root: folder.uri, path: relativePath(folder.uri.fsPath, uri.fsPath) };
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

    async #readFromDisk(uri: vscode.Uri): Promise<void> {
        const file = this.fileOf(uri);
        if (file === undefined || !uri.fsPath.endsWith('.play') || isExcluded(uri, vscode.workspace.getWorkspaceFolder(uri)?.uri.fsPath)) return;
        // A new application.play makes its folder an application of its own, so every file is placed again.
        if (path.basename(uri.fsPath) === applicationFileName && !this.#applications.has(path.dirname(uri.fsPath))) {
            await this.load();
            return;
        }
        try {
            if (file.application.set(file.path, await textOf(uri))) this.#settle();
        } catch {
            this.#remove(uri);
        }
    }

    #remove(uri: vscode.Uri): void {
        if (path.basename(uri.fsPath) === applicationFileName && this.#applications.has(path.dirname(uri.fsPath))) {
            void this.load();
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

// What is open is what counts, saved or not.
async function textOf(uri: vscode.Uri): Promise<string> {
    const open = vscode.workspace.textDocuments.find(document => document.uri.toString() === uri.toString());
    return open?.getText() ?? new TextDecoder().decode(await vscode.workspace.fs.readFile(uri));
}

function isWithin(folder: string, container: string): boolean {
    const relative = path.relative(container, folder);
    return relative !== '' && !relative.startsWith('..') && !path.isAbsolute(relative);
}

function relativePath(folder: string, file: string): string {
    return path.relative(folder, file).split(path.sep).join('/');
}

// Left out of every application: dependencies and hidden folders such as .git or an agent's scratch .ai-work,
// whose copies of a model would otherwise be compiled as part of it. The watcher sees every .play file, so
// the same rule keeps them out when they change.
function isExcluded(uri: vscode.Uri, folder: string | undefined): boolean {
    const segments = (folder === undefined ? uri.fsPath : path.relative(folder, uri.fsPath)).split(/[\\/]/).slice(0, -1);
    return segments.some(segment => segment === 'node_modules' || segment.startsWith('.'));
}
