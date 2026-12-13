// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { RepairFailure } from './RepairFailure';

// Keep this gate in sync with VSCodeExtension/RepairClient.ts. Neither client accepts an unsafe fallback.
export const requiredTools = ['repair-capabilities', 'open-workspace', 'read-workspace', 'propose-repair', 'read-proposal', 'workspace-state', 'discard-proposal', 'apply'];
export const pinnedRepairs = ['PLAY0166', 'PLAY0478'];
const optionalRepairs = ['PLAY0008', 'PLAY0165', 'PLAY0273', 'PLAY0469', 'PLAY0516', 'PLAY0661', 'PLAY0664'];
export const canonicalFormatting = 'CanonicalizeTouchedDocuments';
const pageLimit = 100;
export const previewBudget = 16 * 1024 * 1024;

export function malformed(): never {
    throw new RepairFailure('MalformedContract', 'The repair provider returned an invalid contract response.');
}

export function record(value: unknown): Record<string, unknown> {
    if (!value || typeof value !== 'object' || Array.isArray(value)) malformed();
    return value as Record<string, unknown>;
}

export function text(value: unknown): string {
    if (typeof value !== 'string') malformed();
    return value;
}

export function count(value: unknown): number {
    if (typeof value !== 'number' || !Number.isSafeInteger(value) || value < 0) malformed();
    return value;
}

export function items(value: unknown): unknown[] {
    if (!Array.isArray(value)) malformed();
    return value;
}

export function evidence(value: unknown): string {
    const revision = text(value);
    if (!/^re1:[a-f0-9]{64}$/.test(revision)) malformed();
    return revision;
}

export function relativePath(value: unknown): string {
    const path = text(value);
    if (/[\\:]/.test(path) || path.includes('\0') || path.split('/').some(part => !part || part === '.' || part === '..')) malformed();
    return path;
}

export function revisions(value: unknown) {
    const workspace = record(value);
    const { executableReady } = workspace;
    if (typeof executableReady !== 'boolean') malformed();
    return { revision: text(workspace.revision), catalogRevision: text(workspace.catalogRevision), executableReady };
}

export function verifyRevisions(actual: unknown, expected: ReturnType<typeof revisions>): void {
    const current = revisions(actual);
    if (current.revision !== expected.revision || current.catalogRevision !== expected.catalogRevision) {
        throw new RepairFailure('StaleWorkspace', 'The workspace changed. Inspect it again before reviewing another repair.');
    }
}

export function validateCapabilities(value: unknown): ReadonlySet<string> {
    const caps = record(value);
    if (!hasSupportedVersion(caps) || !hasSafeApply(caps)) throw new RepairFailure('UnsupportedContract', 'The provider does not support the required repair contract v1.');
    text(caps.serverVersion);
    const actions = items(caps.actions).map(record);
    const advertised = new Set<string>();
    for (const code of [...pinnedRepairs, ...optionalRepairs]) {
        const pinned = pinnedRepairs.includes(code);
        const action = actions.find(candidate => candidate.diagnosticCode === code);
        if (action && acceptsAction(action, pinned)) advertised.add(code);
        else if (pinned) throw new RepairFailure('UnsupportedContract', `The provider lacks the required pinned ${code} action.`);
    }
    const limits = record(caps.limits);
    const limitNames = ['retainedProposals', 'bytePageBytes', 'itemPageItems', 'structuredResponseBytes', 'requestCharacters'];
    if (limitNames.some(name => count(limits[name]) < 1)) malformed();
    return advertised;
}

function hasSupportedVersion(caps: Record<string, unknown>): boolean {
    return caps.schema === 'cratis.screenplay.mcp.repair-capabilities' && caps.schemaVersion === 1 && caps.repairContractVersion === 1;
}

function hasSafeApply(caps: Record<string, unknown>): boolean {
    const pin = record(caps.evidence);
    const failures = record(caps.structuredFailures);
    return caps.savedFilesOnly === true && caps.journaledApply === true && record(caps.cancellation).supported === false &&
        pin.version === 1 && pin.revisionPrefix === 're1:' && failures.version === 1 && failures.discriminator === 'failureKind';
}

function acceptsAction(action: Record<string, unknown>, pinned: boolean): boolean {
    if (action.tool !== 'propose-repair' || action.requiredFormatting !== canonicalFormatting || action.pinRepairEvidence !== pinned) return false;
    if (action.diagnosticCode !== 'PLAY0469') return true;
    return action.canFixAll === false && action.individualReviewRequired === true && action.contractChange === true && action.retiresSemanticAddresses === true;
}

export async function readItems(read: (offset: number, limit: number) => Promise<unknown>, revision: string): Promise<unknown[]> {
    const result: unknown[] = [];
    let total: number | undefined;
    let bytes = 0;
    const encoder = new TextEncoder();
    for (;;) {
        const page = record(await read(result.length, pageLimit));
        const pageItems = items(page.items);
        const pageTotal = count(page.totalCount);
        if (page.revision !== revision || page.offset !== result.length || (total !== undefined && total !== pageTotal)) malformed();
        total = pageTotal;
        bytes += encoder.encode(JSON.stringify(pageItems)).length;
        if (total > 10_000 || bytes > previewBudget) throw new RepairFailure('PreviewTooLarge', 'Repair item pages exceed the review budget.');
        if (pageItems.length > pageLimit || result.length + pageItems.length > total) malformed();
        result.push(...pageItems);
        if (page.nextOffset === null && result.length === total) return result;
        if (page.nextOffset !== result.length || !pageItems.length || result.length === total) malformed();
    }
}
