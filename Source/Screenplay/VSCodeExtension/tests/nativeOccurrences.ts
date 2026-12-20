// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { execFileSync, spawnSync } from 'node:child_process';
import { createRequire } from 'node:module';
import * as vscode from 'vscode';

export async function runNativeOccurrences(root: string, extensionPath: string): Promise<void> {
    const model = path.join(root, 'occurrences');
    const copy = path.join(root, 'cli', 'occurrences');
    const source = path.join(model, 'application.play');
    const server = process.env.SCREENPLAY_REPAIR_SERVER;
    assert.ok(server, 'The native host launcher must provide the C# server');
    const compilation = spawnSync(server, ['--warnaserror', model], { encoding: 'utf8', timeout: 30_000 });
    assert.ifError(compilation.error);
    assert.equal(compilation.status, 0, `The native occurrences fixture must compile without diagnostics:\n${compilation.stdout}${compilation.stderr}`);
    await vscode.workspace.getConfiguration('screenplay.repairs').update('modelRoot', model, vscode.ConfigurationTarget.Global);
    const doc = await vscode.workspace.openTextDocument(vscode.Uri.file(source));
    await vscode.window.showTextDocument(doc, { preview: false });
    const original = fs.readFileSync(source);
    const declaration = doc.positionAt(doc.getText().indexOf('Oŕders'));
    const qualifier = doc.positionAt(doc.getText().indexOf('Oŕders.Placing'));
    assert.notDeepEqual(declaration, qualifier);
    const references = () => vscode.commands.executeCommand<vscode.Location[]>('vscode.executeReferenceProvider', doc.uri, qualifier);
    const locations = await references();
    // Compare against the document's own URI: VS Code normalizes a Windows drive letter to lower case.
    assert.deepEqual(locations.map(site => [site.uri.toString(), site.range.start.line, site.range.start.character, doc.getText(site.range)]),
        [declaration, qualifier].map(position => [doc.uri.toString(), position.line, position.character, 'Oŕders']));

    const api = createRequire(path.join(extensionPath, 'package.json'))('vscode') as typeof vscode;
    const warn = api.window.showWarningMessage;
    const info = api.window.showInformationMessage;
    let applyConfirmed = false;
    const notices: string[] = [];
    api.window.showWarningMessage = (async (_message: string, ...items: unknown[]) => {
        if (items.includes('Apply')) { applyConfirmed = true; return 'Apply'; }
        return undefined;
    }) as typeof warn;
    api.window.showInformationMessage = (async (message: string) => { notices.push(message); return undefined; }) as typeof info;
    try {
        try {
            const dirty = new vscode.WorkspaceEdit();
            dirty.insert(doc.uri, new vscode.Position(0, 0), '// unsaved\n');
            assert.ok(await vscode.workspace.applyEdit(dirty));
            assert.deepEqual(await references(), []);
            assert.equal(notices.length, 1, 'A saved-file refusal explains why there are no references');
            assert.deepEqual(fs.readFileSync(source), original);
        } finally {
            await vscode.commands.executeCommand('workbench.action.files.revert');
        }

        // This entry point invokes the registered F2 provider in the real host;
        // it does not drive the rename input widget or the bulk edit service.
        const edit = await vscode.commands.executeCommand<vscode.WorkspaceEdit>('vscode.executeDocumentRenameProvider', doc.uri, qualifier, 'Sales');
        assert.equal(edit.size, 0, 'VS Code receives no mutations from the provider');
        assert.deepEqual(fs.readFileSync(source), original);
        assert.equal(doc.isDirty, false);
        const identity = path.join('.screenplay', 'identities.json');
        assert.equal(fs.existsSync(path.join(model, identity)), false);
        await vscode.commands.executeCommand('screenplay.repair.apply');
        assert.ok(applyConfirmed, 'The provider opened a review with separate Apply consent');
        execFileSync(server, ['rename', 'Oŕders', 'Sales', copy]);
        for (const relative of ['application.play', identity]) assert.deepEqual(fs.readFileSync(path.join(model, relative)), fs.readFileSync(path.join(copy, relative)));
        assert.equal(doc.isDirty, false);
        console.log('NATIVE REFERENCES AND REVIEWED RENAME: qualifier spans, dirty refusal, zero WorkspaceEdit mutations, and reviewed Apply equal to CLI source and identity bytes.');
    } finally {
        api.window.showWarningMessage = warn;
        api.window.showInformationMessage = info;
    }
}
