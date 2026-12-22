// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { givenFiles, sourcesOf } from './given/an_index_host';
import { setLogOutput } from '../Log';
import { SymbolStore, scanText } from '../SymbolStore';
import { ApplicationIndex } from '../ApplicationIndex';

describe('when a listener fails as a reload publishes', () => {
    let loaded: string;
    let sources: Record<string, string>;
    let saves = 0;
    const logged: string[] = [];

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Loaded']]);
        const store: Pick<SymbolStore, 'scan' | 'save'> = {
            scan: scanText,
            save: async () => { saves++; },
        };
        const index = new ApplicationIndex(Promise.resolve(store as SymbolStore));
        index.onDidChange(() => { throw new Error('Listener failed'); });
        setLogOutput({ appendLine: line => logged.push(line) });
        try {
            loaded = await index.load().then(() => 'resolved', () => 'rejected');
            sources = sourcesOf(index, '/repo/model.play');
        } finally {
            setLogOutput(undefined);
            index.dispose();
        }
    });

    it('should resolve the load', () => loaded.should.equal('resolved'));
    it('should publish the files it read', () => sources.should.deep.equal({ 'model.play': 'concept Loaded' }));
    it('should save the symbol store', () => saves.should.equal(1));
    it('should log the listener error', () => logged.some(line => line.includes('Listener failed')).should.be.true);
});
