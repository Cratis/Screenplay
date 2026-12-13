// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { RepairChoice } from './RepairChoice';
import { callTool } from './RepairConnection';
import { count, evidence, malformed, previewBudget, readItems, record, relativePath, revisions, text, verifyRevisions } from './RepairContract';
import { RepairFailure } from './RepairFailure';
import type { RepairPreview } from './RepairPreview';
import type { RepairProvider } from './RepairProvider';

const byteLimit = 48 * 1024;
const sides = ['before', 'after'] as const;
const identityPath = '.screenplay/identities.json';

export async function reviewProposal(provider: RepairProvider, choice: RepairChoice, proposal: Record<string, unknown>, request: {
    proposalId: string;
    workspace: ReturnType<typeof revisions>;
    expectedRepairEvidenceRevision?: string;
}, signal?: AbortSignal) {
    if (proposal.success !== true || proposal.validation !== 'Authoring') malformed();
    const before = request.workspace;
    const after = revisions(proposal.after);
    const pin = request.expectedRepairEvidenceRevision;
    const candidate = pin ? evidence(record(proposal.repairEvidence).candidateRevision) : undefined;
    const verify = (value: Record<string, unknown>) => {
        verifyRevisions(value.before, before);
        verifyRevisions(value.after, after);
        if (!pin) return;
        const bound = record(value.repairEvidence);
        if (bound.beforeRevision !== pin || bound.candidateRevision !== candidate) {
            throw new RepairFailure('StaleWorkspace', 'The proposal no longer matches its reviewed repair evidence.');
        }
    };
    verify(proposal);
    const read = async (args: object) => {
        const result = await callTool(provider, 'read-proposal', {
            proposalId: request.proposalId, ...args, ...(pin ? { expectedRepairEvidenceRevision: pin } : {}),
        }, signal);
        verify(result);
        return result.result;
    };
    const readView = (view: string) => readItems((offset, limit) => read({ view, offset, limit }), after.revision);
    const changeCount = count(proposal.changeCount);
    const changes = await readView('changes');
    if (changes.length !== changeCount) malformed();
    if (changeCount > 64) throw new RepairFailure('PreviewTooLarge', 'Too many files to review this repair.');

    let totalBytes = 0;
    const budget = (bytes: unknown) => {
        const size = count(bytes);
        totalBytes += size;
        if (totalBytes > previewBudget) throw new RepairFailure('PreviewTooLarge', 'The repair exceeds the complete review byte limit.');
        return size;
    };
    const files: RepairPreview['files'][number][] = [];
    for (const value of changes) {
        const change = record(value);
        const documentId = text(change.documentId);
        const paths = { before: null as string | null, after: null as string | null };
        const contents = { before: null as string | null, after: null as string | null };
        for (const view of sides) {
            const path = change[`${view}Path`];
            const size = change[`${view}Bytes`];
            paths[view] = path === null ? null : relativePath(path);
            if ((paths[view] === null) !== (size === null)) malformed();
            contents[view] = await readBytes(async offset => {
                const page = record(await read({ view, documentId, offset, limit: byteLimit }));
                if (page.exists === true && relativePath(page.path) !== paths[view]) malformed();
                return page;
            }, view === 'before' ? before.revision : after.revision, size === null ? null : budget(size));
        }
        files.push({ beforePath: paths.before, afterPath: paths.after, ...contents });
    }

    const state = record(proposal.stateChange);
    if (state.path !== identityPath || typeof state.beforeExists !== 'boolean') malformed();
    const stateContents = { before: null as string | null, after: null as string | null };
    for (const view of sides) {
        const revision = text(state[`${view}Revision`]);
        const size = budget(state[`${view}Bytes`]);
        stateContents[view] = await readBytes(offset => callTool(provider, 'workspace-state', {
            proposalId: request.proposalId, view, expectedStateRevision: revision, offset, limit: byteLimit,
        }, signal), revision, view === 'before' && !state.beforeExists ? null : size, true);
    }
    files.push({ beforePath: state.beforeExists ? identityPath : null, afterPath: identityPath, ...stateContents });

    const authoringDiagnostics = await readView('diagnostics');
    const executableDiagnostics = await readView('executable-diagnostics');
    const droppedComments = await readView('dropped-comments');
    if (authoringDiagnostics.length !== count(proposal.authoringDiagnosticCount) || droppedComments.length !== count(proposal.droppedCommentCount)) malformed();
    const preview: RepairPreview = { choice, files, authoringDiagnostics, executableDiagnostics, executableReady: after.executableReady, droppedComments };
    return { preview, after, changeCount };
}

async function readBytes(read: (offset: number) => Promise<unknown>, revision: string, size: number | null, identity = false): Promise<string | null> {
    if (size === null) {
        if (record(await read(0)).exists !== false || (identity && revision !== 'absent')) malformed();
        return null;
    }
    const bytes = new Uint8Array(size);
    let offset = 0;
    for (;;) {
        const response = record(await read(offset));
        if (response.exists !== true) malformed();
        const page = record(response.content);
        const chunk = decodeChunk(page.bytesBase64);
        if (page.revision !== revision || page.totalBytes !== size || page.offset !== offset || page.byteCount !== chunk.length || offset + chunk.length > size) malformed();
        bytes.set(chunk, offset);
        offset += chunk.length;
        if (page.nextOffset === null && offset === size) break;
        if (page.nextOffset !== offset || !chunk.length || offset === size) malformed();
    }
    if (identity && await sha256(bytes) !== revision) malformed();
    try {
        return new TextDecoder('utf-8', { fatal: true, ignoreBOM: true }).decode(bytes);
    } catch {
        return malformed();
    }
}

function decodeChunk(value: unknown): Uint8Array {
    const encoded = text(value);
    if (encoded.length > 4 * byteLimit / 3 || !/^(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$/.test(encoded)) malformed();
    return Uint8Array.from(atob(encoded), character => character.charCodeAt(0));
}

async function sha256(bytes: Uint8Array<ArrayBuffer>): Promise<string> {
    const digest = await crypto.subtle.digest('SHA-256', bytes);
    return Array.from(new Uint8Array(digest), byte => byte.toString(16).padStart(2, '0')).join('');
}
