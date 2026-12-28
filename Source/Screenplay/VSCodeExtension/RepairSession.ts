// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { randomUUID, createHash } from 'node:crypto';
import * as path from 'node:path';
import { RepairClient, RepairFailure, RepairLaunch, extractInlineEvent, proposeRename, pinnedRepairs, object, text, integer, boolean, array, evidence } from './RepairClient';

import { repairTitle, requireApprovedMetadata, retiredAddressesOf, inlineEventChoices, renameChoices, renameProposalTarget, renameNameError } from './RepairAdvertisedChoices';
import { readEventRenameReport } from './EventRenameReport';
import { SavedVersions } from './SavedVersions';
import { RepairEnvironment } from './RepairEnvironment';
import { RepairLocation } from './RepairLocation';
import { ServerDiagnostic } from './ServerDiagnostic';
import { RenameChoice } from './RenameChoice';
import { RepairChoice } from './RepairChoice';
import { RepairSnapshot } from './RepairSnapshot';
import { PreviewFile } from './PreviewFile';
import { RepairPreview } from './RepairPreview';
import { RetainedRepair } from './RetainedRepair';
import { RepairSourceSnapshot } from './RepairSourceSnapshot';
import type { RepairOccurrenceReport } from './RepairOccurrenceReport';
export type { SavedVersions } from './SavedVersions';
export type { ServerDiagnostic } from './ServerDiagnostic';
export type { RepairPreview } from './RepairPreview';
import { observeRepair, observationHash, repairObservationEnabled, RepairObservation } from './RepairObservation';
const previewBudget = 16 * 1024 * 1024;

export function relativeFile(value: unknown): string {
    const file = text(value);
    if (!file || path.posix.isAbsolute(file) || file.includes('\\') || file.includes(':') || file.split('/').some(part => !part || part === '.' || part === '..')) {
        throw new RepairFailure('MalformedContract', 'Server returned an unsafe relative file path.');
    }
    return file;
}
export function location(value: unknown): RepairLocation {
    const item = object(value);
    const line = integer(item.line), column = integer(item.column);
    if (!line || !column) throw new RepairFailure('MalformedContract', 'Server source positions must be 1-based UTF-16.');
    return { line, column, path: item.path === null ? null : relativeFile(item.path) };
}
export function diagnostic(value: unknown): ServerDiagnostic {
    const item = object(value);
    const severity = text(item.severity);
    if (!['Error', 'Warning', 'Information'].includes(severity)) throw new RepairFailure('MalformedContract', 'Unsupported diagnostic severity.');
    return { code: text(item.code), message: text(item.message), severity, location: location(item.location) };
}
function revisions(value: unknown): { revision: string; catalog: string; executableReady: boolean } {
    const workspace = object(value);
    return { revision: text(workspace.revision), catalog: text(workspace.catalogRevision), executableReady: boolean(workspace.executableReady) };
}
function acceptedProposal(proposal: Record<string, unknown>, isEventRename?: boolean) {
    if (proposal.success !== true || proposal.validation !== 'Authoring') throw new RepairFailure('MalformedContract', 'Expected an accepted authoring proposal.');
    return {
        before: revisions(proposal.before),
        after: revisions(proposal.after),
        review: isEventRename ? { eventRename: readEventRenameReport(proposal.eventRename) } : {},
    };
}
function sameVersions(before: SavedVersions, after: SavedVersions): boolean {
    // Newly opened saved buffers are harmless; changed, closed or replaced original buffers are not.
    return Object.entries(before).every(([uri, version]) => after[uri] === version);
}

function occurrenceMetadata(result: Record<string, unknown>, snapshot: RepairSnapshot): Omit<RepairOccurrenceReport, 'occurrences'> {
    const describe = (value: unknown) => {
        const item = object(value);
        return { name: text(item.name), kind: text(item.kind) };
    };
    const availability = object(result.rename);
    const rename = { available: boolean(availability.available), reason: availability.reason === null ? null : text(availability.reason) };
    const candidates = array(result.candidates).map(describe);
    if (result.target === null) return { target: null, rename, candidates };
    const target = object(result.target), handle = object(target.handle);
    const subject = { revision: text(handle.revision), documentId: text(handle.documentId), path: text(handle.path) };
    if (subject.revision !== snapshot.revision || !snapshot.documents.has(subject.documentId)) throw new RepairFailure('StaleRevision', 'Occurrence target does not belong to the discovered snapshot.');
    return { target: { ...describe(target), handle: subject }, rename, candidates };
}

function readOccurrence(value: unknown, snapshot: RepairSnapshot): RepairOccurrenceReport['occurrences'][number] {
    const item = object(value), site = location(item), length = integer(item.length), role = item.role;
    if (!length || !site.path || snapshot.documents.get(text(item.documentId)) !== site.path || (role !== 'Declaration' && role !== 'Reference')) {
        throw new RepairFailure('MalformedContract', 'Invalid identifier occurrence in the discovered workspace.');
    }
    return { ...site, path: site.path, length, role };
}

// All proposal authority is connection-local. Nothing takes a user-supplied proposal ID, AST or edit.
export class RepairSession {
    readonly #client: RepairClient;
    #epoch = 0;
    #snapshot?: RepairSnapshot;
    #retained?: RetainedRepair;
    readonly #occurrenceSnapshots = new WeakMap<RepairOccurrenceReport, RepairSnapshot>();
    #adoptedRename?: string;
    #busy = false;
    #applying = false;
    #disposed = false;
    #uncertain = false;
    #available = true;
    #reconnectRequired = false;
    #discovery?: { epoch: number; versions: SavedVersions; promise: Promise<RepairSnapshot> };
    get reconnectRequired(): boolean { return this.#reconnectRequired; }
    get available(): boolean { return this.#available && !this.#disposed; }
    get epoch(): number { return this.#epoch; }
    get recoveryRequired(): boolean { return this.#uncertain; }
    /** A dispatched Apply request whose response has not settled; completed uncertain outcomes are not in flight. */
    get applyInFlight(): boolean { return this.#applying; }
    get applyDispatched(): boolean { return this.#retained?.dispatched === true; }
    get renameAdvertised(): boolean { return this.#client.advertised.has(proposeRename); }
    get occurrencesAvailable(): boolean { return this.#client.occurrencesAvailable; }

    #phase = 'idle';
    #proposal?: string;
    metadata(): Omit<RepairObservation, 'seq' | 'at' | 'source'> {
        if (!repairObservationEnabled(this.launch.root)) return {};
        return { ...this.observer, epoch: this.#epoch, capturedEpoch: this.#snapshot?.epoch, disposed: this.#disposed, phase: this.#phase, tokenHash: observationHash(this.#retained?.preview.token), proposalHash: observationHash(this.#proposal ?? this.#retained?.proposalId) };
    }
    trace(source: string, details: Omit<RepairObservation, 'seq' | 'at' | 'source'> = {}): void {
        if (repairObservationEnabled(this.launch.root)) observeRepair(this.launch.root, { source, ...this.metadata(), ...details });
    }
    constructor(readonly launch: RepairLaunch, readonly environment: RepairEnvironment, readonly changed: (cause: string) => void = () => {}, readonly observer: { owner: number; generation: number } = { owner: 0, generation: 0 }) {
        environment.check();
        this.#client = new RepairClient(launch, () => { this.#available = false; this.invalidate('client-close'); });
    }
    async initialize(): Promise<void> {
        try { await this.#client.initialize(); } catch (error) { this.dispose(); throw error; }
    }
    invalidate(cause = 'unspecified'): void {
        const before = this.#epoch;
        this.trace(`invalidate:${cause}:before`, { before });
        ++this.#epoch;
        this.#snapshot = undefined;
        if (!this.#retained?.dispatched) this.discard();
        this.changed(cause);
        this.trace(`invalidate:${cause}:after`, { before, after: this.#epoch });
    }
    dispose(cause = 'session-dispose'): void {
        this.trace(`dispose:${cause}`);
        this.#disposed = true;
        this.#client.close();
        this.invalidate(cause);
    }
    discard(): void {
        const retained = this.#retained;
        if (retained?.dispatched) return; // Retain uncertain outcome for inspection, not reuse.
        this.#retained = undefined;
        if (retained) void this.#client.tool('discard-proposal', { proposalId: retained.proposalId }).catch(() => {});
    }
    async inspectState(): Promise<Record<string, unknown>> {
        if (this.environment.checkRead) this.environment.checkRead();
        else this.environment.check();
        return this.#client.tool('workspace-state', { view: 'status' });
    }
    /** One saved-file call of a read-only C# tool (`diagnostics`, `open-workspace`, `read-workspace`, `migrate`). It never touches proposals or the discovery snapshot. */
    async readTool(name: 'diagnostics' | 'open-workspace' | 'read-workspace' | 'migrate', args: Record<string, unknown>, signal?: AbortSignal): Promise<Record<string, unknown>> {
        if (this.#uncertain || this.#applying) throw new RepairFailure('SessionBusy', 'Finish or inspect the current apply before checking.');
        // The server keeps one active workspace per connection and `open-workspace` clears outstanding proposals,
        // so a read-only caller may never reopen it under a review, a proposal or a running discovery or preview.
        if (name === 'open-workspace' && (this.#retained || this.#proposal !== undefined || this.#busy || this.#discovery || this.#phase !== 'idle')) throw new RepairFailure('SessionBusy', 'A repair review or operation is open; checks must not reopen the workspace.');
        const epoch = this.#epoch;
        const guard = () => {
            if (epoch !== this.#epoch) throw new RepairFailure('StaleEpoch', 'The workspace changed while checking.');
            if (this.environment.checkRead) this.environment.checkRead(); else this.environment.check();
        };
        guard();
        const result = await this.#client.tool(name, args, signal, guard);
        guard();
        return result;
    }
    async discover(signal?: AbortSignal): Promise<{ choices: RepairChoice[]; diagnostics: ServerDiagnostic[] }> {
        if (signal?.aborted) throw new RepairFailure('Cancelled', 'Discovery consumer cancelled.');
        if (this.#uncertain || this.#retained) throw new RepairFailure('SessionBusy', 'Finish the current review, or inspect the uncertain apply outcome first.');
        if (this.#reconnectRequired) throw new RepairFailure('ReconnectRequired', 'Apply was dispatched. Deliberately reconnect after its outcome is classified before another repair.');
        const versions = this.environment.check();
        const epoch = this.#epoch;
        const pending = this.#discovery;
        const sameManifest = (saved: SavedVersions) => sameVersions(saved, versions) && sameVersions(versions, saved);
        if (pending?.epoch === epoch && sameManifest(pending.versions)) return this.#consumeDiscovery(pending.promise, epoch, versions, signal);
        if (this.#busy) throw new RepairFailure('SessionBusy', 'A repair operation is already active; rediscover after it finishes.');
        if (this.#snapshot && sameVersions(this.#snapshot.versions, versions)) return this.#snapshot;
        const operation = { epoch, versions, promise: this.#discover(epoch, versions) };
        this.#discovery = operation;
        void operation.promise.finally(() => { if (this.#discovery === operation) this.#discovery = undefined; }).catch(() => {});
        return this.#consumeDiscovery(operation.promise, epoch, versions, signal);
    }
    async #consumeDiscovery(promise: Promise<RepairSnapshot>, epoch: number, versions: SavedVersions, signal?: AbortSignal): Promise<RepairSnapshot> {
        // Cancelling one consumer never cancels another or the bounded underlying
        // read. The transport retains its deadline and drains every sent response.
        return new Promise((resolve, reject) => {
            const cancelled = () => { signal?.removeEventListener('abort', cancelled); reject(new RepairFailure('Cancelled', 'Discovery consumer cancelled.')); };
            signal?.addEventListener('abort', cancelled, { once: true });
            if (signal?.aborted) cancelled();
            void promise.then(result => {
                if (signal?.aborted) return;
                this.#check(epoch, versions);
                resolve(result);
            }).catch(reject).finally(() => signal?.removeEventListener('abort', cancelled));
        });
    }
    async #discover(epoch: number, versions: SavedVersions): Promise<RepairSnapshot> {
        this.#busy = true;
        this.#phase = 'discovery'; this.trace('discovery:begin', { capturedEpoch: epoch });
        try {
            const opened = revisions(await this.#client.tool('open-workspace', {}, undefined, () => this.#check(epoch, versions)));
            let pinnedEvidence: string | undefined;
            const read = async (view: string): Promise<unknown[]> => this.#items(async offset => {
                const result = await this.#client.tool('read-workspace', {
                    view, offset, limit: 100, expectedRevision: opened.revision, expectedCatalogRevision: opened.catalog,
                    ...(pinnedEvidence ? { expectedRepairEvidenceRevision: pinnedEvidence } : {}),
                }, undefined, () => this.#check(epoch, versions));
                this.#check(epoch, versions);
                const current = revisions(result.workspace);
                const pin = evidence(result.repairEvidenceRevision);
                if (current.revision !== opened.revision || current.catalog !== opened.catalog || (pinnedEvidence && pin !== pinnedEvidence)) throw new RepairFailure('StaleRevision', 'Discovery snapshot changed.');
                pinnedEvidence = pin;
                return object(result.page);
            }, opened.revision);
            const documents = new Map((await read('documents')).map(value => {
                const item = object(value);
                return [text(item.documentId), relativeFile(item.path)];
            }));
            const diagnostics = (await read('diagnostics')).map(diagnostic);
            const choices: RepairChoice[] = [];
            for (const value of await read('repairs')) {
                const item = object(value);
                if (!this.#client.advertised.has(String(item.diagnosticCode))) continue;
                const subject = object(item.subject);
                const source = location(item.location);
                const code = text(item.diagnosticCode);
                requireApprovedMetadata(item, code);
                const handle = { revision: text(subject.revision), documentId: text(subject.documentId), path: text(subject.path) };
                if (handle.revision !== opened.revision || !source.path || documents.get(handle.documentId) !== source.path ||
                    !diagnostics.some(issue => issue.code === code && issue.location.path === source.path && issue.location.line === source.line && issue.location.column === source.column)) continue;
                choices.push({ token: randomUUID(), code, title: repairTitle(code), location: source, subject: handle, ...retiredAddressesOf(code, item) });
            }
            if (this.#client.advertised.has(extractInlineEvent)) {
                const events = await this.#items(async offset => {
                    const result = await this.#client.tool('read-ast', {
                        expectedRevision: opened.revision, kind: 'EventSyntax', includeContent: false, offset, limit: 100,
                    }, undefined, () => this.#check(epoch, versions));
                    this.#check(epoch, versions);
                    const current = revisions(result.workspace);
                    if (current.revision !== opened.revision || current.catalog !== opened.catalog) throw new RepairFailure('StaleRevision', 'Discovery snapshot changed.');
                    return object(result.page);
                }, opened.revision);
                choices.push(...inlineEventChoices(events, opened.revision, documents, location));
            }
            this.#check(epoch, versions);
            this.#snapshot = { epoch, versions, revision: opened.revision, catalog: opened.catalog, evidence: evidence(pinnedEvidence), diagnostics, choices, documents };
            return this.#snapshot;
        } finally { this.#busy = false; this.#phase = 'idle'; this.trace('discovery:end'); }
    }

    async discoverRenames(file: string, signal?: AbortSignal): Promise<Pick<RenameChoice, 'token' | 'name' | 'kind' | 'location'>[]> {
        if (!this.renameAdvertised) return [];
        const discovered = await this.discover(signal);
        const snapshot = this.#snapshot;
        if (!snapshot || discovered !== snapshot) throw new RepairFailure('StaleSelection', 'Rediscover declarations before renaming.');
        this.#check(snapshot.epoch, snapshot.versions);
        if (this.#busy || this.#retained) throw new RepairFailure('SessionBusy', 'Finish the current operation before choosing a rename.');
        const selectedPath = path.join(this.launch.root, relativeFile(file));
        const document = [...snapshot.documents].find(([, source]) => path.relative(path.join(this.launch.root, source), selectedPath) === '');
        if (!document) return [];
        const [documentId, source] = document;
        this.#busy = true;
        try {
            const nodes = await this.#items(async offset => {
                const result = await this.#client.tool('read-ast', {
                    expectedRevision: snapshot.revision, documentId, includeContent: false, offset, limit: 100,
                }, signal, () => this.#check(snapshot.epoch, snapshot.versions));
                const current = revisions(result.workspace);
                if (current.revision !== snapshot.revision || current.catalog !== snapshot.catalog) throw new RepairFailure('StaleRevision', 'Discovery snapshot changed.');
                return object(result.page);
            }, snapshot.revision);
            this.#check(snapshot.epoch, snapshot.versions);
            snapshot.renames = renameChoices(nodes, { revision: snapshot.revision, documentId, path: source }, location);
            return snapshot.renames.map(({ token, name, kind, location }) => ({ token, name, kind, location: { ...location } }));
        } finally { this.#busy = false; }
    }

    async occurrencesAt(file: string, line: number, column: number, signal?: AbortSignal): Promise<RepairOccurrenceReport> {
        if (!this.occurrencesAvailable) throw new RepairFailure('UnsupportedContract', 'Install a Screenplay C# server with read-occurrences.');
        const source = relativeFile(file);
        const saved = this.environment.check();
        if (!this.#snapshot || !sameVersions(this.#snapshot.versions, saved)) await this.discover(signal);
        const snapshot = this.#snapshot;
        if (!snapshot || ![...snapshot.documents.values()].includes(source)) throw new RepairFailure('NoDocument', 'Open a saved Screenplay file in the configured C# model root.');
        const guard = () => {
            if (signal?.aborted) throw new RepairFailure('Cancelled', 'Occurrence lookup cancelled.');
            this.#check(snapshot.epoch, saved);
            this.#check(snapshot.epoch, snapshot.versions);
        };
        // Capture post-discovery buffer versions too: discovery may have been reused
        // when this file was opened after the snapshot was built.
        guard();
        let metadata: Omit<RepairOccurrenceReport, 'occurrences'> | undefined;
        let envelope: string | undefined;
        const items = await this.#items(async offset => {
            const result = await this.#client.tool('read-occurrences', {
                path: source, line, column, expectedRevision: snapshot.revision, offset, limit: 100,
            }, signal, guard);
            guard();
            const current = revisions(result.workspace);
            if (current.revision !== snapshot.revision || current.catalog !== snapshot.catalog) throw new RepairFailure('StaleRevision', 'Occurrence snapshot changed.');
            const pageEnvelope = JSON.stringify([result.target, result.rename, result.candidates]);
            if (!metadata) {
                metadata = occurrenceMetadata(result, snapshot);
                envelope = pageEnvelope;
            } else if (envelope !== pageEnvelope) throw new RepairFailure('MalformedContract', 'Occurrence selection changed between pages.');
            return object(result.page);
        }, snapshot.revision);
        if (!metadata) throw new RepairFailure('MalformedContract', 'Missing occurrence selection.');
        const report = { ...metadata, occurrences: items.map(item => readOccurrence(item, snapshot)) };
        this.#occurrenceSnapshots.set(report, snapshot);
        return report;
    }

    adoptRenameTarget(report: RepairOccurrenceReport): string {
        const snapshot = this.#snapshot;
        const target = report.target;
        const declaration = report.occurrences.find(item => item.role === 'Declaration');
        if (!this.renameAdvertised || !snapshot || this.#occurrenceSnapshots.get(report) !== snapshot || !target || !report.rename.available || !declaration) {
            throw new RepairFailure('StaleSelection', 'Rediscover the declaration before renaming.');
        }
        this.#check(snapshot.epoch, snapshot.versions);
        const token = randomUUID();
        // Each F2 adopts one target; keep only the latest so repeated renames do not grow the snapshot.
        snapshot.renames = (snapshot.renames ?? []).filter(item => item.token !== this.#adoptedRename);
        this.#adoptedRename = token;
        snapshot.renames.push({ token, code: proposeRename, title: `Rename ${target.name}`, location: declaration, subject: target.handle, name: target.name, kind: target.kind });
        return token;
    }

    #renameSelection(choiceToken: string) {
        const snapshot = this.#snapshot;
        const choice = snapshot?.renames?.find(item => item.token === choiceToken);
        if (!snapshot || !choice) throw new RepairFailure('StaleSelection', 'Rediscover declarations before renaming.');
        this.#check(snapshot.epoch, snapshot.versions);
        return { snapshot, choice, expectedName: choice.name };
    }

    renameName(choiceToken: string): string { return this.#renameSelection(choiceToken).expectedName; }

    renameKind(choiceToken: string): string { return this.#renameSelection(choiceToken).choice.kind; }

    async previewRename(choiceToken: string, newName: string, signal?: AbortSignal): Promise<RepairPreview> {
        this.#checkCanReview();
        const { snapshot, choice, expectedName } = this.#renameSelection(choiceToken);
        const error = renameNameError(expectedName, newName, choice.kind);
        if (error) throw new RepairFailure('InvalidRenameName', error);
        return this.#preview(snapshot, choice, {
            tool: proposeRename, args: { ...renameProposalTarget(choice), newName }, eventRename: choice.kind === 'EventSyntax',
        }, signal);
    }

    #checkCanReview(): void {
        if (this.#reconnectRequired) throw new RepairFailure('ReconnectRequired', 'Deliberately reconnect after the Apply outcome before reviewing another repair.');
    }

    // The caller obtains canonical-formatting consent BEFORE invoking this method.
    async preview(choiceToken: string, signal?: AbortSignal, formattingConsented = false): Promise<RepairPreview> {
        this.#checkCanReview();
        const snapshot = this.#snapshot;
        const choice = snapshot?.choices.find(item => item.token === choiceToken);
        if (!snapshot || !choice) throw new RepairFailure('StaleSelection', 'Rediscover this repair before reviewing.');
        this.#check(snapshot.epoch, snapshot.versions);
        const extracting = choice.code === extractInlineEvent;
        if (extracting && !formattingConsented) throw new RepairFailure('FormattingConsentRequired', 'Extracting an inline event requires canonical-formatting consent.');
        return this.#preview(snapshot, choice, {
            tool: extracting ? extractInlineEvent : 'propose-repair',
            args: { ...(!extracting ? { diagnosticCode: choice.code } : {}), subject: choice.subject, formatting: 'CanonicalizeTouchedDocuments' },
        }, signal);
    }

    async #preview(snapshot: RepairSnapshot, choice: RepairChoice, request: { tool: string; args: Record<string, unknown>; eventRename?: boolean }, signal?: AbortSignal): Promise<RepairPreview> {
        if (this.#busy || this.#uncertain) throw new RepairFailure('SessionBusy', 'A repair operation is already active.');
        this.discard();
        this.#busy = true;
        this.#phase = 'preview-collection'; this.trace('preview:begin', { tokenHash: repairObservationEnabled(this.launch.root) ? observationHash(choice.token) : undefined });
        let proposalId: string | undefined;
        const pinned = pinnedRepairs.includes(choice.code);
        try {
            const proposal = await this.#client.tool(request.tool, {
                ...request.args, expectedRevision: snapshot.revision, expectedCatalogRevision: snapshot.catalog,
                ...(pinned ? { pinRepairEvidence: true, expectedRepairEvidenceRevision: snapshot.evidence } : {}),
            }, signal, () => this.#check(snapshot.epoch, snapshot.versions));
            proposalId = text(proposal.proposalId);
            this.#proposal = proposalId; this.trace('preview:proposal');
            const { before, after, review } = acceptedProposal(proposal, request.eventRename);
            const pins = pinned ? object(proposal.repairEvidence) : undefined;
            const beforeEvidence = pins ? evidence(pins.beforeRevision) : '', candidateEvidence = pins ? evidence(pins.candidateRevision) : '';
            if (before.revision !== snapshot.revision || before.catalog !== snapshot.catalog || (pinned && beforeEvidence !== snapshot.evidence)) throw new RepairFailure('StaleRevision', 'Proposal did not bind the discovered evidence.');
            const args = { proposalId, ...(pinned ? { expectedRepairEvidenceRevision: beforeEvidence } : {}) };
            const read = async (view: string): Promise<unknown[]> => this.#items(async offset => {
                const result = await this.#client.tool('read-proposal', { ...args, view, offset, limit: 100 }, signal);
                this.#verifyReview(result, before.revision, after.revision, beforeEvidence, candidateEvidence);
                return object(result.result);
            }, after.revision);
            const changes = await read('changes');
            if (changes.length !== integer(proposal.changeCount) || changes.length > 64) throw new RepairFailure('PreviewTooLarge', 'Incomplete or oversized change plan; Apply is disabled.');
            let bytes = 0;
            const files: PreviewFile[] = [];
            const sourceEntries: { beforePath: unknown; afterPath: unknown; before: Buffer | null; after: Buffer | null }[] = [];
            for (const value of changes) {
                const change = object(value);
                const documentId = text(change.documentId);
                const file: PreviewFile = { path: relativeFile(change.afterPath ?? change.beforePath), before: null, after: null };
                for (const side of ['before', 'after'] as const) {
                    const expectedBytes = change[`${side}Bytes`];
                    const expectedPath = change[`${side}Path`];
                    if (expectedBytes !== null) bytes += integer(expectedBytes);
                    if (bytes > previewBudget) throw new RepairFailure('PreviewTooLarge', 'Complete review exceeds 16 MiB; Apply is disabled.');
                    file[side] = await this.#bytePages(async offset => {
                        const result = await this.#client.tool('read-proposal', { ...args, view: side, documentId, offset, limit: 48 * 1024 }, signal);
                        this.#verifyReview(result, before.revision, after.revision, beforeEvidence, candidateEvidence);
                        const content = object(result.result);
                        if (boolean(content.exists) && relativeFile(content.path) !== expectedPath) throw new RepairFailure('MalformedContract', 'Preview path mismatch.');
                        return content;
                    }, side === 'before' ? before.revision : after.revision, expectedBytes === null ? null : integer(expectedBytes));
                }
                files.push(file);
                sourceEntries.push({ beforePath: change.beforePath, afterPath: change.afterPath, before: file.before, after: file.after });
            }
            const sources = new RepairSourceSnapshot(sourceEntries);
            const state = object(proposal.stateChange);
            if (relativeFile(state.path) !== '.screenplay/identities.json') throw new RepairFailure('MalformedContract', 'Unexpected identity-state path.');
            const identity: PreviewFile = { path: '.screenplay/identities.json', before: null, after: null };
            for (const side of ['before', 'after'] as const) {
                const count = integer(state[`${side}Bytes`]);
                bytes += count;
                if (bytes > previewBudget) throw new RepairFailure('PreviewTooLarge', 'Source and identity review exceed 16 MiB; Apply is disabled.');
                const revision = text(state[`${side}Revision`]);
                identity[side] = await this.#bytePages(async offset => this.#client.tool('workspace-state', { proposalId, view: side, expectedStateRevision: revision, offset, limit: 48 * 1024 }, signal), revision, side === 'before' && !boolean(state.beforeExists) ? null : count);
                const hash = identity[side] === null ? 'absent' : createHash('sha256').update(identity[side]!).digest('hex');
                if (hash !== revision) throw new RepairFailure('MalformedContract', 'Identity-state bytes do not match their revision.');
            }
            files.push(identity);
            const authoring = (await read('diagnostics')).map(diagnostic);
            const executable = (await read('executable-diagnostics')).map(diagnostic);
            const droppedComments = await read('dropped-comments');
            if (authoring.length !== integer(proposal.authoringDiagnosticCount) || droppedComments.length !== integer(proposal.droppedCommentCount)) throw new RepairFailure('MalformedContract', 'Incomplete diagnostic/comment review.');
            this.#check(snapshot.epoch, snapshot.versions);
            const preview: RepairPreview = { token: randomUUID(), binding: { root: this.launch.root, proposalId, beforeRevision: before.revision, afterRevision: after.revision, beforeEvidence, candidateEvidence }, title: choice.title, code: choice.code, files, authoring, executable, executableReady: after.executableReady, droppedComments, ...review, ...(choice.retiredAddresses ? { retiredAddresses: choice.retiredAddresses } : {}) };
            // Only a FULLY collected source AND state review obtains an apply token.
            this.#retained = { preview, snapshot, sources, proposalId, beforeEvidence, candidateEvidence, afterRevision: after.revision, afterCatalog: after.catalog, changeCount: changes.length, dispatched: false };
            this.#phase = 'review'; this.trace('preview:retained');
            return preview;
        } catch (error) {
            if (proposalId) void this.#client.tool('discard-proposal', { proposalId }).catch(() => {});
            throw error;
        } finally { this.#busy = false; this.#proposal = undefined; if (!this.#retained) this.#phase = 'idle'; this.trace('preview:end'); }
    }

    async apply(token: string): Promise<void> {
        const retained = this.#retained;
        if (!retained || retained.preview.token !== token || retained.dispatched || this.#busy || this.#uncertain) throw new RepairFailure('UnauthorizedApply', 'Apply requires an outstanding complete preview from this session.');
        const snapshot = retained.snapshot;
        this.#check(snapshot.epoch, snapshot.versions);
        this.#busy = true;
        this.#applying = true;
        try {
            const result = await this.#client.tool('apply', {
                proposalId: retained.proposalId, expectedRevision: snapshot.revision, expectedCatalogRevision: snapshot.catalog,
                ...(retained.beforeEvidence ? { expectedRepairEvidenceRevision: retained.beforeEvidence } : {}),
            }, undefined, () => {
                this.#check(snapshot.epoch, snapshot.versions);
                retained.sources.check(this.launch.root);
            }, () => {
                retained.dispatched = true; // Write attempt: no cancellation or retry after this boundary.
                this.#reconnectRequired = true; // Barrier starts at dispatch, not an incidental rename.
                this.invalidate('apply-dispatch'); // Retain the dispatched record, but expire all old review authority.
            });
            const installed = revisions(result.workspace);
            if (result.success !== true || result.validation !== 'Authoring' || installed.revision !== retained.afterRevision || installed.catalog !== retained.afterCatalog || integer(result.plannedChanges) !== retained.changeCount || integer(result.installedDocuments) !== retained.changeCount) throw new RepairFailure('ApplyOutcomeUnknown', 'Apply did not report a verified installation.', result);
            this.#retained = undefined;
            this.invalidate('apply-installed');
        } catch (error) {
            if (retained.dispatched) {
                this.#uncertain = true;
                throw new RepairFailure('ApplyOutcomeUnknown', 'Apply was dispatched. Changes may exist. Do not retry; inspect workspace-state and review recovery separately.', error);
            }
            if (error instanceof RepairFailure && error.kind === 'StaleSource') this.invalidate('stale-source');
            throw error;
        } finally { this.#busy = false; this.#applying = false; }
    }

    #check(epoch: number, versions: SavedVersions): void {
        if (this.#disposed || epoch !== this.#epoch) {
            this.trace(this.#disposed ? 'guard:disposed' : 'guard:epoch', { capturedEpoch: epoch });
            throw new RepairFailure('StaleEpoch', 'The workspace changed. Rediscover and review a fresh repair.');
        }
        if (!sameVersions(versions, this.environment.check())) {
            this.trace('guard:saved-versions', { capturedEpoch: epoch });
            throw new RepairFailure('StaleBuffer', 'A saved buffer version changed. Rediscover this repair.');
        }
    }
    #verifyReview(value: Record<string, unknown>, before: string, after: string, base: string, candidate: string): void {
        if (revisions(value.before).revision !== before || revisions(value.after).revision !== after) throw new RepairFailure('StaleRevision', 'Retained preview revisions changed.');
        if (base) {
            const pins = object(value.repairEvidence);
            if (evidence(pins.beforeRevision) !== base || evidence(pins.candidateRevision) !== candidate) throw new RepairFailure('StaleRevision', 'Retained preview evidence changed.');
        }
    }
    async #items(read: (offset: number) => Promise<Record<string, unknown>>, revision: string): Promise<unknown[]> {
        const result: unknown[] = [];
        let collectedBytes = 0;
        let total: number | undefined;
        do {
            const page = await read(result.length);
            if (text(page.revision) !== revision || integer(page.offset) !== result.length) throw new RepairFailure('MalformedContract', 'Item page revision/offset mismatch.');
            const size = integer(page.totalCount);
            if (size > 10_000 || (total !== undefined && size !== total)) throw new RepairFailure('PreviewTooLarge', 'Item pages exceed the complete-review budget.');
            total = size;
            const items = array(page.items);
            collectedBytes += Buffer.byteLength(JSON.stringify(items), 'utf8');
            if (collectedBytes > previewBudget) throw new RepairFailure('PreviewTooLarge', 'Item pages exceed the 16 MiB metadata-cache budget; complete review is refused.');
            if (items.length > 100 || result.length + items.length > size) throw new RepairFailure('MalformedContract', 'Invalid item page length.');
            result.push(...items);
            if (page.nextOffset === null) {
                if (result.length !== size) throw new RepairFailure('MalformedContract', 'Truncated item pages.');
                return result;
            }
            if (!items.length || integer(page.nextOffset) !== result.length) throw new RepairFailure('MalformedContract', 'Nonprogressing item page.');
        } while (result.length < 10_000);
        throw new RepairFailure('PreviewTooLarge', 'Too many item pages.');
    }
    async #bytePages(read: (offset: number) => Promise<Record<string, unknown>>, revision: string, count: number | null): Promise<Buffer | null> {
        const chunks: Buffer[] = [];
        let offset = 0;
        do {
            const content = await read(offset);
            if (!boolean(content.exists)) {
                if (count !== null || offset) throw new RepairFailure('MalformedContract', 'Missing reviewed bytes.');
                return null;
            }
            if (count === null || count > previewBudget) throw new RepairFailure('PreviewTooLarge', 'Unexpected or oversized reviewed bytes.');
            const page = object(content.content);
            const encoded = text(page.bytesBase64);
            if (encoded.length > 4 * 64 * 1024 || !/^(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?$/.test(encoded)) throw new RepairFailure('MalformedContract', 'Invalid byte page base64.');
            const bytes = Buffer.from(encoded, 'base64');
            if (text(page.revision) !== revision || integer(page.totalBytes) !== count || integer(page.offset) !== offset || integer(page.byteCount) !== bytes.length || offset + bytes.length > count) throw new RepairFailure('MalformedContract', 'Byte page binding/length mismatch.');
            chunks.push(bytes);
            offset += bytes.length;
            if (page.nextOffset === null) {
                if (offset !== count) throw new RepairFailure('MalformedContract', 'Truncated byte preview; Apply disabled.');
                const complete = Buffer.concat(chunks);
                try { new TextDecoder('utf-8', { fatal: true }).decode(complete); }
                catch { throw new RepairFailure('MalformedContract', 'Reviewed source or identity bytes are not strict UTF-8; Apply is disabled.'); }
                return complete;
            }
            if (!bytes.length || integer(page.nextOffset) !== offset) throw new RepairFailure('MalformedContract', 'Nonprogressing byte page.');
        } while (offset <= previewBudget);
        throw new RepairFailure('PreviewTooLarge', 'Preview byte budget exceeded.');
    }
}
