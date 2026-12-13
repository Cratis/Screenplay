// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { RepairChoice } from './RepairChoice';
import { call, callTool, checkCancellation } from './RepairConnection';
import { canonicalFormatting, items, pinnedRepairs, record, requiredTools, text, validateCapabilities } from './RepairContract';
import { discoverRepairs } from './RepairDiscovery';
import { RepairFailure } from './RepairFailure';
import type { RepairPreview } from './RepairPreview';
import type { RepairProvider } from './RepairProvider';
import { reviewProposal } from './RepairReview';

const staleKinds = ['StaleWorkspace', 'StaleRevision', 'DiskDrift', 'IdentityStateDrift', 'RepairEvidenceDrift', 'UnknownProposal'];

/** Opt-in repair flow for one host-owned server workspace. It never reads or edits a Monaco model. */
export class RepairClient {
    #snapshot?: Awaited<ReturnType<typeof discoverRepairs>>;
    #review?: Awaited<ReturnType<typeof reviewProposal>> & { proposalId: string; applyArgs: object };
    #busy = false;
    #inspectionRequired = false;

    readonly #provider: RepairProvider | undefined;
    readonly #isDirty: () => boolean;

    constructor(provider: RepairProvider | undefined, isDirty: () => boolean) {
        this.#provider = provider;
        this.#isDirty = isDirty;
    }

    /** Returns the actions the host may offer. An absent or incompatible provider has no actions. */
    async discover(signal?: AbortSignal): Promise<readonly RepairChoice[]> {
        const provider = this.#provider;
        if (!provider) return [];
        return this.#exclusive(async () => {
            this.#requireInspectionComplete();
            this.#snapshot = undefined;
            this.#review = undefined; // open-workspace clears server proposals; never apply an old preview.
            const advertised = await this.#capabilities(provider, signal);
            if (!advertised.size) return [];
            try {
                this.#snapshot = await discoverRepairs(provider, advertised, signal);
                return Array.from(this.#snapshot.choices.keys());
            } catch (error) {
                if (error instanceof RepairFailure && error.kind === 'ProviderFailure') return [];
                throw error;
            }
        });
    }

    /** Obtain formatting consent before calling this. No preview is applied automatically. */
    async propose(choice: RepairChoice, formattingConsent: boolean, signal?: AbortSignal): Promise<RepairPreview> {
        return this.#exclusive(async () => {
            this.#requireInspectionComplete();
            const snapshot = this.#snapshot;
            const subject = snapshot?.choices.get(choice);
            const provider = this.#provider;
            if (!provider || !snapshot || !subject) throw new RepairFailure('StaleSelection', 'Inspect the workspace and select a current repair.');
            this.#checkSaved();
            checkCancellation(signal);
            if (formattingConsent !== true) throw new RepairFailure('FormattingConsentRequired', 'Allow canonical formatting of touched documents before proposing a repair.');
            await this.#discard(provider, signal);
            this.#checkSaved();
            checkCancellation(signal);
            const pin = pinnedRepairs.includes(choice.code);
            const expected = { ...snapshot.expected, ...(pin ? { expectedRepairEvidenceRevision: snapshot.pin } : {}) };
            let proposalId: string | undefined;
            try {
                const proposal = await callTool(provider, 'propose-repair', {
                    ...expected, diagnosticCode: choice.code, subject, formatting: canonicalFormatting, ...(pin ? { pinRepairEvidence: true } : {}),
                }, signal);
                proposalId = text(proposal.proposalId);
                const review = await reviewProposal(provider, choice, proposal, { proposalId, workspace: snapshot.workspace, ...expected }, signal);
                checkCancellation(signal);
                this.#checkSaved();
                this.#review = { ...review, proposalId, applyArgs: { ...expected, proposalId } };
                return review.preview;
            } catch (error) {
                if (proposalId) void callTool(provider, 'discard-proposal', { proposalId }).catch(() => {});
                if (error instanceof RepairFailure && staleKinds.includes(error.kind)) this.#snapshot = undefined;
                throw error;
            }
        });
    }

    /** Only a current, fully reviewed proposal can authorize one apply call. */
    async apply(preview: RepairPreview, signal?: AbortSignal): Promise<{ readonly reloadRequired: true }> {
        return this.#exclusive(async () => {
            const review = this.#review;
            const provider = this.#provider;
            if (!provider || !review || review.preview !== preview) throw new RepairFailure('UnauthorizedApply', 'Apply requires the current complete preview.');
            this.#checkSaved();
            checkCancellation(signal);
            // After dispatch, success, staleness and an unknown outcome all consume this preview.
            this.#review = undefined;
            this.#snapshot = undefined;
            try {
                const result = await callTool(provider, 'apply', review.applyArgs, signal);
                verifyInstallation(result, review);
                return { reloadRequired: true };
            } catch (error) {
                if (error instanceof RepairFailure && staleKinds.includes(error.kind)) throw error;
                this.#inspectionRequired = true;
                throw new RepairFailure('ApplyOutcomeUnknown', 'Apply was dispatched and may have changed the workspace. Inspect its state before trying another repair.');
            }
        });
    }

    /** Read-only inspection after an uncertain apply; an interrupted operation is not recovered automatically. */
    async inspectState(signal?: AbortSignal): Promise<Readonly<Record<string, unknown>> | undefined> {
        const provider = this.#provider;
        if (!provider) return undefined;
        return this.#exclusive(async () => {
            const state = await callTool(provider, 'workspace-state', { view: 'status' }, signal);
            if (record(state.recovery).pending === false) this.#inspectionRequired = false;
            return state;
        });
    }

    async discardPreview(signal?: AbortSignal): Promise<void> {
        const provider = this.#provider;
        if (provider) await this.#exclusive(() => this.#discard(provider, signal));
    }

    async #capabilities(provider: RepairProvider, signal?: AbortSignal): Promise<ReadonlySet<string>> {
        try {
            const listed = record(await call(provider, 'tools/list', {}, signal));
            const names = new Set(items(listed.tools).map(tool => text(record(tool).name)));
            if (requiredTools.some(tool => !names.has(tool))) return new Set();
            return validateCapabilities(await callTool(provider, 'repair-capabilities', {}, signal));
        } catch {
            checkCancellation(signal);
            return new Set();
        }
    }

    async #discard(provider: RepairProvider, signal?: AbortSignal): Promise<void> {
        const review = this.#review;
        if (!review) return;
        this.#review = undefined;
        await callTool(provider, 'discard-proposal', { proposalId: review.proposalId }, signal);
    }

    #checkSaved(): void {
        if (this.#isDirty() !== false) {
            throw new RepairFailure('DirtyBuffer', 'The editor has unsaved changes relative to the server. Save or discard them before proposing or applying a repair.');
        }
    }

    #requireInspectionComplete(): void {
        if (this.#inspectionRequired) throw new RepairFailure('ApplyOutcomeUnknown', 'Inspect the server workspace state before discovering or reviewing a repair.');
    }

    async #exclusive<T>(operation: () => Promise<T>): Promise<T> {
        if (this.#busy) throw new RepairFailure('SessionBusy', 'A repair request is already in progress.');
        this.#busy = true;
        try {
            return await operation();
        } finally {
            this.#busy = false;
        }
    }
}

function verifyInstallation(result: Record<string, unknown>, review: Awaited<ReturnType<typeof reviewProposal>>): void {
    if (result.success !== true || result.validation !== 'Authoring' || result.plannedChanges !== review.changeCount || result.installedDocuments !== review.changeCount) {
        throw new RepairFailure('ApplyOutcomeUnknown', 'The server did not confirm installation of the reviewed repair.');
    }
    const workspace = record(result.workspace);
    if (workspace.revision !== review.after.revision || workspace.catalogRevision !== review.after.catalogRevision) {
        throw new RepairFailure('ApplyOutcomeUnknown', 'The installed revisions do not match the reviewed repair.');
    }
}
