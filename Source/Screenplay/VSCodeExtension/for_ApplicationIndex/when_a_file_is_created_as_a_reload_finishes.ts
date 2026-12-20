// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { changeFile, createFile, givenFiles, heldRead, readDisk, sourcesOf } from './given/an_index_host';
import { host } from './given/index_host_state';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

describe('when a file is created as a reload finishes', () => {
    let announced: Record<string, string> | undefined;
    let awaited: Record<string, string>;
    const expected = {
        'created.play': 'concept Created',
        'edited.play': 'concept Edited',
        'model.play': 'concept Model',
        'slow.play': 'concept Slow',
    };

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Model'], ['/repo/edited.play', 'concept Old'], ['/repo/slow.play', 'concept Slow']]);
        const slow = heldRead();
        const late = heldRead();
        const model = vscode.Uri.file('/repo/model.play');
        let modelReads = 0;
        host.readFile.mockImplementation(async uri => {
            if (uri.fsPath === '/repo/slow.play') return slow.read(uri);
            if (uri.fsPath === '/repo/created.play') return late.read(uri);
            // Keep new events arriving while changes are being reconciled, through what was the last replay round.
            if (uri.fsPath === model.fsPath && ++modelReads > 1 && modelReads <= 6) {
                changeFile(model);
                if (modelReads === 6) {
                    host.disk.set('/repo/created.play', 'concept Created');
                    createFile(vscode.Uri.file('/repo/created.play'));
                    host.disk.set('/repo/edited.play', 'concept Edited');
                    changeFile(vscode.Uri.file('/repo/edited.play'));
                }
            }
            return readDisk(uri);
        });
        const index = new ApplicationIndex();
        const subscription = index.onDidChange(() => { announced ??= sourcesOf(index, '/repo/model.play'); });
        const reload = index.load();
        const application = index.applicationAt(vscode.Uri.file('/repo')).then(result =>
            Object.fromEntries(result?.sources.map(source => [source.path, source.source]) ?? []));
        await slow.started;
        changeFile(model);
        slow.release();
        await late.started;
        late.release();
        await reload;
        awaited = await application;
        subscription.dispose();
        index.dispose();
    });

    it('should publish the create and edit in the event and to waiting callers', () =>
        [announced, awaited].should.deep.equal([expected, expected]));
});
