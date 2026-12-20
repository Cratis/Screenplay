// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterAll, beforeAll, describe, it, vi } from 'vitest';
import { changeFile, gate, givenFiles, heldRead, sourcesOf } from './given/an_index_host';
import { setLogOutput } from '../Log';
import { host } from './given/index_host_state';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';
import { WorkspaceApplication } from '../WorkspaceApplication';

// The change read is the last turn the reload waits for; applying it to the published index throws after
// the reload has recorded it, so nothing else is queued to publish the finished reload.
describe('when the last turn of a reload fails', () => {
    let sources: Record<string, string>;
    const logged: string[] = [];
    const tick = () => new Promise(resolve => setTimeout(resolve, 0));

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Old']]);
        const index = new ApplicationIndex();
        await index.load();
        setLogOutput({ appendLine: line => logged.push(line) });
        try {
            const listing = gate();
            host.findFiles.mockImplementationOnce(async () => {
                await listing.wait;
                return [vscode.Uri.file('/repo/model.play')];
            });
            const held = heldRead();
            host.readFile.mockImplementationOnce(held.read);
            const reload = index.load();
            host.disk.set('/repo/model.play', 'concept New');
            changeFile(vscode.Uri.file('/repo/model.play'));
            await held.started;
            listing.release();
            await tick();
            vi.spyOn(WorkspaceApplication.prototype, 'set').mockImplementationOnce(() => {
                throw new Error('Could not scan');
            });
            held.release();
            await reload;
            sources = sourcesOf(index, '/repo/model.play');
        } finally {
            setLogOutput(undefined);
            index.dispose();
        }
    });

    afterAll(() => vi.restoreAllMocks());

    it('should publish the reload with the recorded change', () => sources.should.deep.equal({ 'model.play': 'concept New' }));
    it('should log the error', () => logged.some(line => line.includes('Could not scan')).should.be.true);
});
