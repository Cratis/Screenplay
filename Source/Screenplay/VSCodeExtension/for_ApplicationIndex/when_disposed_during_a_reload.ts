// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { beforeAll, describe, it } from 'vitest';
import { givenFiles, heldRead } from './given/an_index_host';
import { SymbolStore, scanText } from '../SymbolStore';
import { host } from './given/index_host_state';
import * as vscode from 'vscode';
import { ApplicationIndex } from '../ApplicationIndex';

describe('when disposed during a reload', () => {
    let paths: string[] | undefined;
    let notifications = 0;
    let saves = 0;

    beforeAll(async () => {
        givenFiles([['/repo/model.play', 'concept Model']]);
        const held = heldRead();
        host.readFile.mockImplementation(held.read);
        const store: Pick<SymbolStore, 'scan' | 'save'> = {
            scan: scanText,
            save: async () => { saves++; },
        };
        const index = new ApplicationIndex(Promise.resolve(store as SymbolStore));
        index.onDidChange(() => { notifications++; });
        const reload = index.load();
        await held.started;
        index.dispose();
        held.release();
        await reload;
        paths = (await index.applicationAt(vscode.Uri.file('/repo')))?.paths;
    });

    it('should not publish, notify or save the result of the pending read', () =>
        [paths, notifications, saves].should.deep.equal([undefined, 0, 0]));
});
