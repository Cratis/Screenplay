// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { givenFiles, heldRead, readDisk, sourcesOf } from './given/an_index_host';
import { host } from './given/index_host_state';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

describe('when a listed file becomes excluded during a read', () => {
    let published: Record<string, string>;
    let nested: string[] | undefined;

    beforeAll(async () => {
        givenFiles([['/repo/sub/application.play', ''], ['/repo/sub/model.play', 'concept Model']]);
        const held = heldRead();
        host.readFile.mockImplementation(uri => uri.fsPath.endsWith('application.play') ? held.read(uri) : readDisk(uri));
        const index = new ApplicationIndex();
        const reload = index.load();
        await held.started;
        host.exclude = { 'sub/application.play': true };
        held.release();
        await reload;
        published = sourcesOf(index, '/repo/application.play');
        nested = (await index.applicationAt(vscode.Uri.file('/repo/sub')))?.paths;
        index.dispose();
    });

    it('should publish neither the excluded marker nor an application rooted there', () =>
        [published, nested].should.deep.equal([{ 'sub/model.play': 'concept Model' }, undefined]));
});
