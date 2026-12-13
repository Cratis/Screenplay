// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { RepairClient } from '../repairs/RepairClient';
import { capabilities, givenRepairProvider, repairReply, reply, tools } from './given/a_repair_provider';

describe('when discovering server-backed repairs', () => {
    it('offers no repairs without a provider', async () => {
        const client = new RepairClient(undefined, () => false);

        await expect(client.discover()).resolves.toEqual([]);
    });

    it.each(tools)('offers no repairs if the provider omits %s', async missing => {
        const { client, call } = givenRepairProvider();
        call.mockResolvedValueOnce({ tools: tools.filter(name => name !== missing).map(name => ({ name })) });

        await expect(client.discover()).resolves.toEqual([]);
        expect(call.mock.calls.map(([tool]) => tool)).toEqual(['tools/list']);
    });

    it.each([
        { schema: 'other' }, { schemaVersion: 2 }, { repairContractVersion: 2 },
        { savedFilesOnly: false }, { journaledApply: false }, { evidence: { version: 1, revisionPrefix: 're2:' } },
        { structuredFailures: { version: 1, discriminator: 'error' } }, { cancellation: { supported: true } },
        { actions: capabilities.actions.slice(1) }, { limits: { ...capabilities.limits, itemPageItems: 0 } },
    ])('offers no repairs for incompatible capabilities: %o', async mismatch => {
        const { client, call } = givenRepairProvider();
        call.mockImplementation(async (tool, args) => tool === 'repair-capabilities' ? reply({ ...capabilities, ...mismatch }) : repairReply(tool, args));

        await expect(client.discover()).resolves.toEqual([]);
        expect(call.mock.calls.map(([tool]) => tool)).toEqual(['tools/list', 'repair-capabilities']);
    });

    it('offers no repairs when the provider is unreachable', async () => {
        const { client, call } = givenRepairProvider();
        call.mockRejectedValueOnce(new Error('Offline'));

        await expect(client.discover()).resolves.toEqual([]);
    });
});
