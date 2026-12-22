// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { changeFile, gate, givenFiles, sourcesOf } from './given/an_index_host';
import { setLogOutput } from '../Log';
import { host } from './given/index_host_state';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

describe('when a live refresh cannot read a file', () => {
    let sources: Record<string, string>;

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Loaded']]);
        const index = new ApplicationIndex();
        await index.load();
        const failed = gate();
        setLogOutput({ appendLine: failed.release });
        try {
            host.readFile.mockRejectedValueOnce(Object.assign(new Error('Access denied'), { code: 'EACCES' }));
            changeFile(vscode.Uri.file('/repo/model.play'));
            await failed.wait;
            sources = sourcesOf(index, '/repo/model.play');
        } finally {
            setLogOutput(undefined);
            index.dispose();
        }
    });

    it('should keep the copy the reload read successfully', () => sources.should.deep.equal({ 'model.play': 'concept Loaded' }));
});
