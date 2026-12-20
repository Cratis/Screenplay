// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it, vi } from 'vitest';
import { SymbolStore, scanText } from '../SymbolStore';
import { ApplicationIndex, givenFiles, heldRead, host, vscode } from './given/an_index_host';

describe('when disposed during a reload', () => {
    let paths: string[] | undefined;
    const changed = vi.fn();
    const save = vi.fn(async () => {});

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Model']]);
        const held = heldRead();
        host.readFile.mockImplementation(held.read);
        const store: Pick<SymbolStore, 'scan' | 'save'> = { scan: scanText, save };
        const index = new ApplicationIndex(Promise.resolve(store as SymbolStore));
        index.onDidChange(changed);
        const reload = index.load();
        await held.started;
        index.dispose();
        held.release();
        await reload;
        paths = (await index.applicationAt(vscode.Uri.file('/repo')))?.paths;
    });

    it('should not publish, notify or save the result of the pending read', () =>
        [paths, changed.mock.calls.length, save.mock.calls.length].should.deep.equal([undefined, 0, 0]));
});
