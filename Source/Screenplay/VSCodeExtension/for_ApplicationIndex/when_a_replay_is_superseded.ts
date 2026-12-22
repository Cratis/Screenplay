// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { changeFile, createFile, givenFiles, heldRead, readDisk, sourcesOf } from './given/an_index_host';
import { host } from './given/index_host_state';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

describe('when a replay is superseded', () => {
    let searches: number;
    const published: Record<string, string>[] = [];
    let currentPaths: string[] | undefined;

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Model'], ['/repo/slow.play', 'concept Slow']]);
        const slow = heldRead();
        const replay = heldRead();
        const current = heldRead();
        let modelReads = 0;
        let currentReads = 0;
        host.readFile.mockImplementation(uri => {
            if (uri.fsPath === '/repo/slow.play') return slow.read(uri);
            if (uri.fsPath === '/repo/model.play' && ++modelReads === 2) return replay.read(uri);
            if (uri.fsPath === '/repo/current.play' && ++currentReads === 1) return current.read(uri);
            return readDisk(uri);
        });
        const index = new ApplicationIndex();
        index.onDidChange(() => published.push(sourcesOf(index, '/repo/current.play')));
        const stale = index.load();
        await slow.started;
        changeFile(vscode.Uri.file('/repo/model.play'));
        host.disk.set('/repo/sub/application.play', '');
        createFile(vscode.Uri.file('/repo/sub/application.play'));
        slow.release();
        await replay.started;

        host.disk = new Map([['/repo/current.play', 'concept Current']]);
        const superseding = index.load();
        await current.started;
        // Finish the old replay while the superseding snapshot is still reading. On the base this tries
        // to restart the search for the journaled marker, superseding the current load in turn.
        replay.release();
        await stale;
        current.release();
        await superseding;
        currentPaths = (await index.applicationAt(vscode.Uri.file('/repo')))?.paths;
        searches = host.findFiles.mock.calls.length;
        index.dispose();
    });

    it('should publish only the current search without starting another one', () =>
        [searches, published, currentPaths].should.deep.equal([2, [{ 'current.play': 'concept Current' }], ['current.play']]));
});
