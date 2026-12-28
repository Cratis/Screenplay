// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeEach, afterEach, describe, it, expect, vi } from 'vitest';
import { should } from 'chai';
import { RepairSourceSnapshot } from '../RepairSourceSnapshot';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { removeSpecFixtureDirectory, specFixtureDirectory } from '../tests/specFixtureDirectory';

const host = vi.hoisted(() => ({ trusted: true, uiKind: 1, folders: [] as { uri: { scheme: string; fsPath: string } }[], documents: [] as { uri: { scheme: string; fsPath: string; toString(): string; with?(change: { scheme: string }): { fsPath: string } }; version: number; isDirty: boolean; getText?(): string }[], settings: new Map<string, Record<string, unknown>>() }));
vi.mock('vscode', () => ({
    workspace: { get isTrusted() { return host.trusted; }, get workspaceFolders() { return host.folders; }, get textDocuments() { return host.documents; }, getConfiguration: () => ({ inspect: (key: string) => host.settings.get(key) }) },
    env: { get uiKind() { return host.uiKind; } }, UIKind: { Web: 2 },
}));
import { checkRepairEnvironment, userRepairConfiguration, repairBuffersSynchronized } from '../RepairCodeActions';
should();
let root: string;
beforeEach(() => {
    root = specFixtureDirectory('repair-environment-');
    host.trusted = true; host.uiKind = 1;
    host.folders = [{ uri: { scheme: 'file', fsPath: root } }]; host.documents = [];
    host.settings = new Map([
        ['enabled', { defaultValue: false, globalValue: true }], ['executable', { globalValue: process.execPath }],
        ['arguments', { globalValue: ['mcp'] }], ['modelRoot', { globalValue: root }],
    ]);
});
afterEach(() => {
    removeSpecFixtureDirectory(root + '-alias.play');
    removeSpecFixtureDirectory(root + '-tools');
    removeSpecFixtureDirectory(root);
});
it('requires explicit User opt-in and a user-installed absolute executable', () => {
    expect(checkRepairEnvironment(userRepairConfiguration())).toEqual({});
    host.settings.set('enabled', { defaultValue: false });
    expect(userRepairConfiguration).toThrow('opt-in');
    host.settings.set('enabled', { globalValue: true });
    host.settings.set('executable', { globalValue: './project/server' });
    expect(userRepairConfiguration).toThrow('absolute');
});
for (const scope of ['workspaceValue', 'workspaceFolderValue', 'workspaceLanguageValue', 'workspaceFolderLanguageValue']) it(`rejects ${scope} even when it matches the approved executable`, () => {
    host.settings.set('executable', { globalValue: process.execPath, [scope]: process.execPath });
    expect(userRepairConfiguration).toThrow('User settings');
});
it('refuses trust, browser and virtual workspace hosts rather than pretending to spawn', () => {
    const launch = userRepairConfiguration(); host.trusted = false;
    expect(() => checkRepairEnvironment(launch)).toThrow('trusted'); host.trusted = true;
    host.uiKind = 2; expect(() => checkRepairEnvironment(launch)).toThrow('native'); host.uiKind = 1;
    host.folders[0].uri.scheme = 'vscode-vfs'; expect(() => checkRepairEnvironment(launch)).toThrow('filesystem');
});
it('refuses a missing binary, a changed executable configuration and a linked root', () => {
    const launch = userRepairConfiguration();
    host.settings.set('executable', { globalValue: path.join(root, 'missing') });
    expect(() => checkRepairEnvironment(userRepairConfiguration())).toThrow('user-installed');
    expect(() => checkRepairEnvironment(launch)).toThrow('configuration changed');
    const linked = path.join(root, 'linked'); fs.symlinkSync(root, linked, process.platform === 'win32' ? 'junction' : 'dir');
    host.settings.set('modelRoot', { globalValue: linked }); host.settings.set('executable', { globalValue: process.execPath });
    expect(() => checkRepairEnvironment(userRepairConfiguration())).toThrow('physical root');
});
describe('when the executable is reachable through a workspace folder', () => {
    let tools: string;
    const executable = (file: string) => { fs.writeFileSync(file, '', { mode: 0o755 }); return file; };
    const authorize = (file: string) => { host.settings.set('executable', { globalValue: file }); return () => checkRepairEnvironment(userRepairConfiguration()); };
    beforeEach(() => { tools = root + '-tools'; fs.mkdirSync(tools); });

    it('should accept an executable beside the workspace folder', () => { expect(authorize(executable(path.join(tools, 'server')))()).toEqual({}); });
    it('should refuse an executable inside the folder', () => { expect(authorize(executable(path.join(root, 'server')))).toThrow('outside every workspace folder'); });
    it('should refuse an executable inside a folder added after it was approved', () => {
        const check = authorize(executable(path.join(tools, 'server')));
        expect(check()).toEqual({});
        host.folders.push({ uri: { scheme: 'file', fsPath: tools } });
        expect(check).toThrow('outside every workspace folder');
    });
    // Directory junctions need no privileges on Windows, unlike file symlinks.
    const link = (target: string, file: string) => fs.symlinkSync(target, file, process.platform === 'win32' ? 'junction' : 'dir');
    it('should refuse a link inside the folder that leads outside', () => {
        executable(path.join(tools, 'server')); link(tools, path.join(root, 'bin'));
        expect(authorize(path.join(root, 'bin', 'server'))).toThrow('outside every workspace folder');
    });
    it('should refuse a link outside the folder that leads inside', () => {
        executable(path.join(root, 'server')); link(root, path.join(tools, 'bin'));
        expect(authorize(path.join(tools, 'bin', 'server'))).toThrow('outside every workspace folder');
    });
    if (process.platform !== 'win32') { // Windows resolves '..' before links, and file symlinks need privileges there.
        it('should refuse a parent step that leaves a link inside the folder', () => {
            const nested = path.join(root, 'nested'); fs.mkdirSync(nested); link(nested, path.join(tools, 'bin'));
            executable(path.join(root, 'server')); executable(path.join(tools, 'server'));
            expect(authorize(`${tools}/bin/../server`)).toThrow('outside every workspace folder');
        });
        it('should refuse a differently cased path to a link inside the folder', context => {
            const bin = path.join(root, 'bin'); fs.mkdirSync(bin);
            fs.symlinkSync(executable(path.join(tools, 'server')), path.join(bin, 'server'));
            const recased = path.join(path.dirname(root), path.basename(root).toUpperCase(), 'BIN', 'server');
            if (!fs.existsSync(recased)) context.skip(); // Case-sensitive filesystem: a different, missing file.
            expect(authorize(recased)).toThrow('outside every workspace folder');
        });
    }
    if (process.platform === 'win32') it('should accept a parent step from the folder to a sibling', () => {
        executable(path.join(tools, 'server'));
        expect(authorize(`${root}\\..\\${path.basename(tools)}\\server`)()).toEqual({});
    });
    it('should ignore another workspace folder that is unavailable', () => {
        host.folders.push({ uri: { scheme: 'file', fsPath: path.join(tools, 'disconnected') } });
        expect(authorize(executable(path.join(tools, 'server')))()).toEqual({});
    });
});
it('does not consider a saved-but-stale buffer synchronized after a successful disk apply', () => {
    const preview = { token: 'reviewed', title: 'repair', code: 'PLAY0478', files: [{ path: 'application.play', before: Buffer.from('old'), after: Buffer.from('new') }], authoring: [], executable: [], executableReady: false, droppedComments: [] };
    host.documents = [{ uri: { scheme: 'file', fsPath: path.join(root, 'application.play'), toString: () => 'source' }, version: 1, isDirty: false, getText: () => 'old' }];
    expect(repairBuffersSynchronized(root, preview)).toBe(false);
    host.documents[0].getText = () => 'new';
    expect(repairBuffersSynchronized(root, preview)).toBe(true);
    host.documents.push({ uri: { scheme: 'file', fsPath: path.join(root, 'new-attachment.cs'), toString: () => 'attachment' }, version: 2, isDirty: true });
    expect(repairBuffersSynchronized(root, preview)).toBe(false);
    expect(host.documents[1].isDirty).toBe(true);
    if (process.platform !== 'win32') { // File symlinks require additional privileges on Windows; do not pretend to test them.
        fs.writeFileSync(path.join(root, 'application.play'), 'new');
        const alias = root + '-alias.play';
        fs.symlinkSync(path.join(root, 'application.play'), alias);
        host.documents = [{ uri: { scheme: 'file', fsPath: alias, toString: () => 'alias' }, version: 3, isDirty: true, getText: () => 'typed after dispatch' }];
        expect(repairBuffersSynchronized(root, preview)).toBe(false);
        host.documents[0].isDirty = false;
        host.documents[0].getText = () => 'stale but saved';
        host.documents.unshift({ uri: { scheme: 'file', fsPath: path.join(root, 'application.play'), toString: () => 'physical' }, version: 4, isDirty: false, getText: () => 'new' });
        expect(repairBuffersSynchronized(root, preview)).toBe(false);
    }
    host.documents = [];
    expect(repairBuffersSynchronized(root, preview)).toBe(true);
});
for (const scheme of ['file', 'untitled']) for (const file of ['sibling.play', 'Handler.cs', '.screenplay/identities.json', 'new-attachment.ts']) it(`refuses unsaved ${scheme} ${file} without autosave; read-only recovery inspection preserves it`, () => {
    host.documents = [{ uri: { scheme, fsPath: path.join(root, file), toString: () => file }, version: 7, isDirty: true }];
    const launch = userRepairConfiguration();
    expect(() => checkRepairEnvironment(launch)).toThrow('Save or discard');
    expect(checkRepairEnvironment(launch, true)).toEqual({ [file]: 7 });
    expect(host.documents[0].isDirty).toBe(true);
    expect(repairBuffersSynchronized(root, { token: 'test', title: 'test', code: 'PLAY0478', files: [], authoring: [], executable: [], executableReady: false, droppedComments: [] })).toBe(false);
});
it('should refuse changed disk bytes even when a clean saved buffer still shows the reviewed text', () => {
    const before = Buffer.from('reviewed');
    const getText = vi.fn(() => before.toString('utf8'));
    host.documents = [{ uri: { scheme: 'file', fsPath: path.join(root, 'application.play'), toString: () => 'source' }, version: 7, isDirty: false, getText }];
    const launch = userRepairConfiguration();
    const snapshot = new RepairSourceSnapshot([{ beforePath: 'application.play', afterPath: 'application.play', before, after: Buffer.from('candidate') }]);
    fs.writeFileSync(path.join(root, 'application.play'), before);
    snapshot.check(root);
    fs.writeFileSync(path.join(root, 'application.play'), 'external');
    checkRepairEnvironment(launch).should.deep.equal({ source: 7 });
    (() => snapshot.check(root)).should.throw().with.property('kind', 'StaleSource');
    getText.mock.calls.should.have.length(0);
});
it('normalizes an associated untitled destination using file-scheme filesystem semantics', () => {
    const launch = userRepairConfiguration();
    host.documents = [{ uri: { scheme: 'untitled', fsPath: path.join(root + '-outside', 'scheme-dependent-path'), toString: () => 'associated-untitled', with: change => {
        expect(change).toEqual({ scheme: 'file' });
        return { fsPath: path.join(root, 'Handler.cs') };
    } }, version: 3, isDirty: true }];
    expect(() => checkRepairEnvironment(launch)).toThrow('Save or discard');
    host.documents[0].isDirty = false;
    expect(checkRepairEnvironment(launch)).toEqual({ 'associated-untitled': 3 });
});
it('blocks ambiguous untitled destinations but not proven outside-root associated paths', () => {
    const launch = userRepairConfiguration();
    host.documents = [{ uri: { scheme: 'untitled', fsPath: 'Untitled-1', toString: () => 'untitled:Untitled-1' }, version: 1, isDirty: true }];
    expect(() => checkRepairEnvironment(launch)).toThrow('root cannot be established');
    for (const scheme of ['file', 'untitled']) {
        host.documents = [{ uri: { scheme, fsPath: path.join(root + '-outside', 'sibling.play'), toString: () => scheme }, version: 1, isDirty: true }];
        expect(checkRepairEnvironment(launch)).toEqual({});
        host.documents[0].uri.fsPath = path.join(root, 'folder', '..', 'sibling.play');
        expect(() => checkRepairEnvironment(launch)).toThrow('Save or discard');
    }
});
