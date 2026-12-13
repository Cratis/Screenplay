// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { RepairChoice } from './RepairChoice';
import { callTool } from './RepairConnection';
import { canonicalFormatting, count, evidence, items, malformed, readItems, record, relativePath, revisions, text, verifyRevisions } from './RepairContract';
import { RepairFailure } from './RepairFailure';
import type { RepairProvider } from './RepairProvider';

const titles: Readonly<Record<string, string>> = {
    PLAY0008: 'Use the suggested primitive type',
    PLAY0165: 'Use the suggested property type',
    PLAY0166: 'Declare the missing produced event',
    PLAY0273: 'Use the suggested member type',
    PLAY0469: 'Remove the inline identifier payload (changes the event contract)',
    PLAY0478: 'Change routing: explicitly route to the command identifier',
    PLAY0516: 'Reorder the authored timeline (review import changes)',
    PLAY0661: 'Supply every command-read key part by name',
    PLAY0664: 'Remove the redundant production route',
};

export async function discoverRepairs(provider: RepairProvider, advertised: ReadonlySet<string>, signal?: AbortSignal) {
    const workspace = revisions(await callTool(provider, 'open-workspace', {}, signal));
    const expected = { expectedRevision: workspace.revision, expectedCatalogRevision: workspace.catalogRevision };
    let pin: string | undefined;
    const read = (view: string) => readItems(async (offset, limit) => {
        const response = await callTool(provider, 'read-workspace', {
            view, offset, limit, ...expected, ...(pin ? { expectedRepairEvidenceRevision: pin } : {}),
        }, signal);
        verifyRevisions(response.workspace, workspace);
        const current = evidence(response.repairEvidenceRevision);
        if (pin && pin !== current) throw new RepairFailure('StaleWorkspace', 'Repair evidence changed. Inspect the workspace again.');
        pin = current;
        return response.page;
    }, workspace.revision);

    const documents = new Map((await read('documents')).map(value => {
        const document = record(value);
        return [text(document.documentId), relativePath(document.path)];
    }));
    const diagnostics = (await read('diagnostics')).map(record);
    const choices = new Map<RepairChoice, object>();
    for (const value of await read('repairs')) {
        const item = record(value);
        const code = text(item.diagnosticCode);
        if (!advertised.has(code)) continue;
        const { path, line, column } = record(item.location);
        const location = { path: relativePath(path), line: count(line), column: count(column) };
        if (!location.line || !location.column) malformed();
        const subject = record(item.subject);
        const documentId = text(subject.documentId);
        if (subject.revision !== workspace.revision || documents.get(documentId) !== location.path) continue;
        if (!diagnostics.some(diagnostic => matchesDiagnostic(diagnostic, code, location))) continue;
        const metadata = reviewMetadata(item, code);
        const choice = Object.freeze({ code, title: titles[code], location: Object.freeze(location), ...metadata });
        choices.set(choice, { revision: workspace.revision, documentId, path: text(subject.path) });
    }
    return { workspace, expected, pin: evidence(pin), choices };
}

function matchesDiagnostic(diagnostic: Record<string, unknown>, code: string, location: RepairChoice['location']): boolean {
    if (diagnostic.code !== code) return false;
    const origin = record(diagnostic.location);
    return origin.path === location.path && origin.line === location.line && origin.column === location.column;
}

function reviewMetadata(item: Record<string, unknown>, code: string) {
    if (item.requiredFormatting !== canonicalFormatting || (['PLAY0478', 'PLAY0469'].includes(code) && item.canFixAll !== false)) malformed();
    if (code !== 'PLAY0469') return {};
    const retiredSemanticAddresses = items(item.retiredSemanticAddresses);
    if (!retiredSemanticAddresses.length || retiredSemanticAddresses.length > 64) malformed();
    return { retiredSemanticAddresses };
}
