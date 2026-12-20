// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import { ApplicationIndex, changeFile, createFile, givenFiles, heldRead, host, readDisk, sourcesOf, vscode } from './given/an_index_host';

describe('when a replay is superseded', () => {
    let searches: number;
    const published = vi.fn();

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Model'], ['/repo/slow.play', 'concept Slow']]);
        const slow = heldRead();
        const replay = heldRead();
        let modelReads = 0;
        host.readFile.mockImplementation(uri => {
            if (uri.fsPath === '/repo/slow.play') return slow.read(uri);
            if (uri.fsPath === '/repo/model.play' && ++modelReads === 2) return replay.read(uri);
            return readDisk(uri);
        });
        const index = new ApplicationIndex();
        index.onDidChange(() => published(sourcesOf(index, '/repo/model.play')));
        const stale = index.load();
        await slow.started;
        changeFile(vscode.Uri.file('/repo/model.play'));
        host.disk.set('/repo/sub/application.play', '');
        createFile(vscode.Uri.file('/repo/sub/application.play'));
        slow.release();
        await replay.started;

        host.disk = new Map([['/repo/current.play', 'concept Current']]);
        await index.load();
        replay.release();
        await stale.catch(() => undefined);
        searches = host.findFiles.mock.calls.length;
        index.dispose();
    });

    it('should publish only the current search without starting another one', () =>
        [searches, published.mock.calls].should.deep.equal([2, [[{ 'current.play': 'concept Current' }]]]));
});
