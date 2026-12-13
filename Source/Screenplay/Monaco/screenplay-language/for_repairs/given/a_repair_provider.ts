// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { vi } from 'vitest';
import { RepairClient } from '../../repairs/RepairClient';

export const tools = ['repair-capabilities', 'open-workspace', 'read-workspace', 'propose-repair', 'read-proposal', 'workspace-state', 'discard-proposal', 'apply'];
export const formatting = 'CanonicalizeTouchedDocuments';
export const evidence = 're1:' + 'a'.repeat(64);
const before = { revision: 'base', catalogRevision: 'catalog', executableReady: false };
const after = { revision: 'candidate', catalogRevision: 'candidate-catalog', executableReady: true };
const pin = { beforeRevision: evidence, candidateRevision: 're1:' + 'b'.repeat(64) };
const binding = { before, after, repairEvidence: pin };
const path = 'application.play';
const location = { path, line: 1, column: 1 };
export const subject = { revision: before.revision, documentId: 'document', path: 'commands/0/produces/0' };
const action = (diagnosticCode: string) => ({ diagnosticCode, tool: 'propose-repair', requiredFormatting: formatting, pinRepairEvidence: true });
const stateRevision = '44136fa355b3678a1146ad16f7e8649e94fb4fc21fe77e8310c060f61caaff8a'; // SHA-256 of '{}'.

export const capabilities = {
    schema: 'cratis.screenplay.mcp.repair-capabilities', schemaVersion: 1, repairContractVersion: 1, serverVersion: '1.0.0',
    savedFilesOnly: true, journaledApply: true, evidence: { version: 1, revisionPrefix: 're1:' },
    structuredFailures: { version: 1, discriminator: 'failureKind' }, cancellation: { supported: false },
    limits: { retainedProposals: 16, bytePageBytes: 192 * 1024, itemPageItems: 200, structuredResponseBytes: 1024 * 1024, requestCharacters: 512 * 1024 },
    actions: [action('PLAY0166'), action('PLAY0478')],
};

function page(items: unknown[], revision: string) {
    return { items, revision, offset: 0, totalCount: items.length, nextOffset: null };
}

function content(value: string, revision: string, offset: number) {
    const chunk = value.slice(offset, offset + 3);
    const next = offset + chunk.length;
    return { exists: true, path, content: { bytesBase64: btoa(chunk), byteCount: chunk.length, totalBytes: value.length, offset, revision, nextOffset: next < value.length ? next : null } };
}

export function reply(structuredContent: object, isError = false) {
    return { isError, structuredContent };
}

export function repairReply(tool: string, args: object): unknown {
    const { view, offset } = args as { view?: string; offset?: number };
    switch (tool) {
        case 'tools/list': return { tools: tools.map(name => ({ name })) };
        case 'repair-capabilities': return reply(capabilities);
        case 'open-workspace': return reply(before);
        case 'read-workspace': {
            const byView: Readonly<Record<string, unknown[]>> = {
                documents: [{ path, documentId: subject.documentId }],
                diagnostics: [{ code: 'PLAY0166', location }],
                repairs: [{ diagnosticCode: 'PLAY0166', location, subject, requiredFormatting: formatting }],
            };
            return reply({ workspace: before, repairEvidenceRevision: evidence, page: page(byView[view ?? ''], before.revision) });
        }
        case 'propose-repair': return reply({
            ...binding, success: true, validation: 'Authoring', proposalId: 'proposal', changeCount: 1, authoringDiagnosticCount: 0, droppedCommentCount: 0,
            stateChange: { path: '.screenplay/identities.json', beforeExists: false, beforeBytes: 0, beforeRevision: 'absent', afterBytes: 2, afterRevision: stateRevision },
        });
        case 'read-proposal': {
            const byView: Readonly<Record<string, unknown>> = {
                before: content('old text', before.revision, offset ?? 0),
                after: content('new text', after.revision, offset ?? 0),
                changes: page([{ documentId: subject.documentId, beforePath: path, afterPath: path, beforeBytes: 8, afterBytes: 8 }], after.revision),
            };
            return reply({ ...binding, result: byView[view ?? ''] ?? page([], after.revision) });
        }
        case 'workspace-state':
            if (view === 'status') return reply({ recovery: { pending: false } });
            return reply(view === 'before' ? { exists: false } : content('{}', stateRevision, offset ?? 0));
        case 'apply': return reply({ success: true, validation: 'Authoring', workspace: after, plannedChanges: 1, installedDocuments: 1 });
        case 'discard-proposal': return reply({ discarded: true });
        default: throw new Error('Unexpected repair provider tool.');
    }
}

export function givenRepairProvider() {
    const call = vi.fn(async (tool: string, args: object, _signal?: AbortSignal): Promise<unknown> => repairReply(tool, args));
    const isDirty = vi.fn(() => false);
    const client = new RepairClient({ call }, isDirty);
    const choose = async () => (await client.discover())[0];
    return { client, call, isDirty, choose, preview: async () => client.propose(await choose(), true) };
}
