// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { evidence, formatting, givenRepairProvider, repairReply, reply, subject } from './given/a_repair_provider';

describe('when reviewing and applying server-backed repairs', () => {
    it('discovers and reviews without a write, then applies the reviewed proposal and asks the host to reload', async () => {
        const { client, call, choose } = givenRepairProvider();
        const choice = await choose();
        expect(call.mock.calls.map(([tool]) => tool)).toEqual(['tools/list', 'repair-capabilities', 'open-workspace', 'read-workspace', 'read-workspace', 'read-workspace']);
        const preview = await client.propose(choice, true);
        const revisions = { expectedRevision: 'base', expectedCatalogRevision: 'catalog', expectedRepairEvidenceRevision: evidence };

        expect(preview.files.map(({ before, after }) => [before, after])).toEqual([['old text', 'new text'], [null, '{}']]);
        expect(call).toHaveBeenCalledWith('propose-repair', { diagnosticCode: 'PLAY0166', subject, formatting, pinRepairEvidence: true, ...revisions }, undefined);
        expect(call.mock.calls.some(([tool]) => tool === 'apply')).toBe(false);
        await expect(client.apply(preview)).resolves.toEqual({ reloadRequired: true });
        expect(call).toHaveBeenLastCalledWith('apply', { proposalId: 'proposal', ...revisions }, undefined);
        await expect(client.apply(preview)).rejects.toMatchObject({ kind: 'UnauthorizedApply' });
    });

    it('requires consent to canonical formatting before requesting a proposal', async () => {
        const { client, call, choose } = givenRepairProvider();
        const choice = await choose();
        call.mockClear();

        await expect(client.propose(choice, false)).rejects.toMatchObject({ kind: 'FormattingConsentRequired' });
        expect(call).not.toHaveBeenCalled();
    });

    it.each(['propose', 'apply'] as const)('refuses to %s while the buffer is dirty without calling the provider', async phase => {
        const { client, call, isDirty, choose } = givenRepairProvider();
        const choice = await choose();
        const perform = phase === 'propose' ? () => client.propose(choice, true) : client.apply.bind(client, await client.propose(choice, true));
        isDirty.mockReturnValue(true);
        call.mockClear();

        await expect(perform()).rejects.toMatchObject({ kind: 'DirtyBuffer' });
        expect(call).not.toHaveBeenCalled();
    });

    it.each(['StaleWorkspace', 'StaleRevision'])('retires the preview when apply reports %s', async failureKind => {
        const { client, call, preview } = givenRepairProvider();
        const reviewed = await preview();
        call.mockResolvedValueOnce(reply({ failureKind }, true));

        await expect(client.apply(reviewed)).rejects.toMatchObject({ kind: failureKind });
        await expect(client.apply(reviewed)).rejects.toMatchObject({ kind: 'UnauthorizedApply' });
        await expect(client.propose(reviewed.choice, true)).rejects.toMatchObject({ kind: 'StaleSelection' });
        expect(call.mock.calls.filter(([tool]) => tool === 'apply')).toHaveLength(1);
    });

    it('reports a provider failure while proposing without authorizing apply', async () => {
        const { client, call, choose } = givenRepairProvider();
        const choice = await choose();
        call.mockRejectedValueOnce(new Error('Provider details must not reach the display.'));

        await expect(client.propose(choice, true)).rejects.toMatchObject({ kind: 'ProviderFailure' });
        expect(call.mock.calls.some(([tool]) => tool === 'apply')).toBe(false);
    });

    it.each(['stale evidence', 'truncated changes'])('refuses a review with %s', async problem => {
        const { client, call, choose } = givenRepairProvider();
        const choice = await choose();
        call.mockImplementation(async (tool, args) => {
            const result = repairReply(tool, args);
            if (tool !== 'read-proposal') return result;
            const structured = (result as { structuredContent: object }).structuredContent;
            return problem === 'stale evidence' ? reply({ ...structured, repairEvidence: { beforeRevision: 'other' } }) : reply({ ...structured, result: { revision: 'candidate', items: [], totalCount: 1, offset: 0, nextOffset: null } });
        });

        await expect(client.propose(choice, true)).rejects.toMatchObject({ kind: problem === 'stale evidence' ? 'StaleWorkspace' : 'MalformedContract' });
        expect(call.mock.calls.some(([tool]) => tool === 'apply')).toBe(false);
    });
});
