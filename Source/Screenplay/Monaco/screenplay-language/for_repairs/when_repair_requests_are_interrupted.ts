// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { givenRepairProvider, reply } from './given/a_repair_provider';

describe('when repair requests are interrupted', () => {
    it('cancels a proposal on the supplied signal even if the provider does not respond', async () => {
        const { client, call, choose } = givenRepairProvider();
        const choice = await choose();
        const controller = new AbortController();
        const dispatched = new Promise<AbortSignal | undefined>(resolve => {
            call.mockImplementationOnce(async (_tool, _args, signal) => {
                resolve(signal);
                return new Promise(() => {});
            });
        });
        const pending = client.propose(choice, true, controller.signal);
        const cancelled = expect(pending).rejects.toMatchObject({ kind: 'Cancelled' });

        expect(await dispatched).toBe(controller.signal);
        controller.abort();

        await cancelled;
        expect(call.mock.calls.some(([tool]) => tool === 'read-proposal' || tool === 'apply')).toBe(false);
    });

    it.each(['lost response', 'unconfirmed installation', 'cancelled apply'] as const)('requires re-inspection before retry after %s', async outcome => {
        const { client, call, preview } = givenRepairProvider();
        const reviewed = await preview();
        const controller = new AbortController();
        if (outcome === 'lost response') call.mockRejectedValueOnce(new Error('Disconnected'));
        if (outcome === 'unconfirmed installation') call.mockResolvedValueOnce(reply({ success: true }));
        if (outcome === 'cancelled apply') call.mockImplementationOnce(async () => {
            controller.abort();
            return new Promise(() => {});
        });

        await expect(client.apply(reviewed, controller.signal)).rejects.toMatchObject({ kind: 'ApplyOutcomeUnknown' });
        await expect(client.apply(reviewed)).rejects.toMatchObject({ kind: 'UnauthorizedApply' });
        await expect(client.discover()).rejects.toMatchObject({ kind: 'ApplyOutcomeUnknown' });
        call.mockResolvedValueOnce(reply({ recovery: { pending: true } }));
        await client.inspectState();
        await expect(client.discover()).rejects.toMatchObject({ kind: 'ApplyOutcomeUnknown' });
        await client.inspectState();
        await expect(client.discover()).resolves.toHaveLength(1);
        expect(call.mock.calls.filter(([tool]) => tool === 'apply')).toHaveLength(1);
    });
});
