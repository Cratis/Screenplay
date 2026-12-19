// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as path from 'node:path';
import * as vscode from 'vscode';
import { ApplicationSyntax, CompilationResult, compileApplication, parse, PlayFileSource } from '@cratis/screenplay-compiler';
import { fileImports } from '@cratis/screenplay-language';
import { compileEventModelApplication } from '@cratis/screenplay-event-models';
import { isExcluded } from '../ApplicationIndex';
import { applicationFileName, findApplicationRoot } from './ApplicationRoot';
import { filesOf, narrowTo, scopeOf } from './boardScope';
import type { WorkspaceApplication } from '../WorkspaceApplication';

// The applications the editor already holds, so the board draws what diagnostics compiled instead of reading
// and compiling the application again.
export interface HeldApplications {
    applicationAt(root: vscode.Uri): Promise<WorkspaceApplication | undefined>;
}

// What the board compiles for a document: the application it belongs to, under the name the board shows.
export interface BoardCompilation {
    readonly name: string;
    readonly root?: vscode.Uri;
    // Every .play file the board compiled, named relative to the root. These are the only files it may open.
    readonly files: readonly string[];
    readonly result: CompilationResult<ApplicationSyntax>;
    readonly wholeApplication?: ApplicationSyntax;
}

// Compiles the application a document belongs to and draws the document's share of it. Inside a folder
// application that is every .play file of the folder, compiled together so every slice is drawn against what the
// whole application declares - but the board shows what the document stands for: its own slices, the slices of
// the files it imports, and for a module or feature file the slices placed in what it declares. The folder's
// application.play stands for the whole application, and so does a file with no slice to show, such as one that
// only declares concepts or types. Text that is open and unsaved is what is compiled, for the document itself
// and for every other file of the folder. A document of its own that imports files is the root of the
// application its imports make up. A folder application the editor already holds is drawn from that.
export async function compileForBoard(document: vscode.TextDocument, held?: HeldApplications): Promise<BoardCompilation> {
    const workspaceFolder = vscode.workspace.getWorkspaceFolder(document.uri)?.uri;
    const root = document.uri.scheme === 'file'
        ? await findApplicationRoot(document.uri.fsPath, workspaceFolder?.fsPath, exists)
        : undefined;
    if (root === undefined) {
        const name = nameOf(document.uri.fsPath);
        if (document.uri.scheme !== 'file' || fileImports(document.getText().split(/\r?\n/)).length === 0) {
            return { name, files: [], result: parse(document.getText()) };
        }
        // Imports are relative to the document's folder and may climb out of it, so every file of the workspace
        // folder is named relative to the document's folder.
        const folder = vscode.Uri.file(path.dirname(document.uri.fsPath));
        const documents = new Map((await sourcesBeneath(workspaceFolder ?? folder, folder)).map(source => [source.path, source.source]));
        documents.set(path.basename(document.uri.fsPath), document.getText());
        const rootFile = path.basename(document.uri.fsPath);
        const result = compileApplication(documents, [rootFile]);
        // Only the files the compile reached - the document and what it imports - may be opened from the board.
        const reached = new Set(result.documents.map(document => document.path));
        reached.add(rootFile);
        return { name, root: folder, files: [...reached], result };
    }
    return compileFolderApplication(document, root, held);
}

// The board for a document of a folder application: the whole application, narrowed to what the document
// stands for unless it is application.play or stands for nothing narrower.
async function compileFolderApplication(document: vscode.TextDocument, root: string, held?: HeldApplications): Promise<BoardCompilation> {
    const rootUri = vscode.Uri.file(root);
    // An index that could not load has already reported why; the board reads its own folder instead.
    const holding = await held?.applicationAt(rootUri).catch(() => undefined);
    const sources = holding?.sources ?? await sourcesBeneath(rootUri, rootUri);
    const application = holding?.eventModelCompilation() ?? compileEventModelApplication(sources, applicationFileName);
    const whole = { name: path.basename(root), root: rootUri, files: sources.map(source => source.path), result: application, wholeApplication: application.value };
    const documentPath = path.relative(root, document.uri.fsPath).split(path.sep).join('/');
    if (documentPath === applicationFileName) {
        return whole;
    }
    const narrowed = narrowTo(application.value, scopeOf(documentPath, new Map(sources.map(source => [source.path, source.source])), application));
    if (narrowed === undefined) {
        return whole;
    }
    const files = filesOf(narrowed);
    files.add(documentPath);
    const diagnostics = application.diagnostics.filter(diagnostic => diagnostic.location.path === undefined || files.has(diagnostic.location.path));
    return {
        name: nameOf(document.uri.fsPath),
        root: rootUri,
        files: whole.files,
        wholeApplication: application.value,
        result: { value: narrowed, diagnostics, success: !diagnostics.some(diagnostic => diagnostic.severity === 'error') },
    };
}

// The .play files beneath a folder, named relative to another. The search starts at the workspace folder, because
// VS Code applies files.exclude relative to the folder searched, and the index searches from there too; then what
// the workspace excludes is left out and the files are restricted to the folder searched.
async function sourcesBeneath(folder: vscode.Uri, relativeTo: vscode.Uri): Promise<PlayFileSource[]> {
    const workspaceFolder = vscode.workspace.getWorkspaceFolder(folder);
    const within = workspaceFolder === undefined ? '' : path.relative(workspaceFolder.uri.fsPath, folder.fsPath).split(path.sep).join('/');
    const pattern = within === '' ? '**/*.play' : `${within}/**/*.play`;
    const base = workspaceFolder ?? folder;
    const files = (await vscode.workspace.findFiles(new vscode.RelativePattern(base, pattern)))
        .filter(file => !isExcluded(file, vscode.workspace.getWorkspaceFolder(file)?.uri.fsPath ?? folder.fsPath));
    return Promise.all(files.map(file => read(file, relativeTo)));
}

async function read(file: vscode.Uri, root: vscode.Uri): Promise<PlayFileSource> {
    const open = vscode.workspace.textDocuments.find(document => document.uri.toString() === file.toString());
    const source = open?.getText() ?? new TextDecoder().decode(await vscode.workspace.fs.readFile(file));
    return { path: path.relative(root.fsPath, file.fsPath).split(path.sep).join('/'), source };
}

async function exists(filePath: string): Promise<boolean> {
    try {
        await vscode.workspace.fs.stat(vscode.Uri.file(filePath));
        return true;
    } catch {
        return false;
    }
}

function nameOf(filePath: string): string {
    return path.basename(filePath, '.play');
}
