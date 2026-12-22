// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { randomUUID } from 'node:crypto';
import { RepairFailure, extractInlineEvent, proposeRename, object, text, array } from './RepairClient';
import { RenameChoice } from './RenameChoice';
import { RepairChoice } from './RepairChoice';
import { RepairLocation } from './RepairLocation';

const maximumRetiredAddresses = 64;
const individuallyReviewed = ['PLAY0478', 'PLAY0469'];
const titles: Record<string, string> = {
    PLAY0008: 'Use the suggested primitive type',
    PLAY0165: 'Use the suggested property type',
    PLAY0273: 'Use the suggested member type',
    PLAY0516: 'Reorder the authored timeline (review import changes)',
    PLAY0478: 'Change routing: explicitly route to the command identifier',
    PLAY0661: 'Supply every command-read key part by name',
    PLAY0469: 'Remove the inline identifier payload (changes the event contract)',
    PLAY0664: 'Remove the redundant production route'
};

/** The consent title of a repair choice; the pinned production repair is the default. */
export function repairTitle(code: string): string {
    return titles[code] ?? 'Declare the missing produced event';
}

/** Refuses repair metadata that does not match the contract the editor implements. */
export function requireApprovedMetadata(item: Record<string, unknown>, code: string): void {
    if (item.requiredFormatting !== 'CanonicalizeTouchedDocuments' || (individuallyReviewed.includes(code) && item.canFixAll !== false)) {
        throw new RepairFailure('MalformedContract', 'Repair metadata does not match the approved contract.');
    }
}

function describe(value: unknown): string {
    const address = object(value);
    const parts = array(address.parts).map(part => `${text(object(part).kind)} ${text(object(part).key)}`);
    return `${text(address.kind)}: ${parts.join(' / ')}`;
}

/** A contract-changing repair must name what it retires; the review is bound to that exact, bounded list. */
export function retiredAddressesOf(code: string, item: Record<string, unknown>): { retiredAddresses?: string[] } {
    if (code !== 'PLAY0469') return {};
    const addresses = array(item.retiredSemanticAddresses);
    if (!addresses.length || addresses.length > maximumRetiredAddresses) {
        throw new RepairFailure('MalformedContract', 'The repair must list between 1 and 64 retired semantic addresses.');
    }
    return { retiredAddresses: addresses.map(describe) };
}

/** The AST's inlineEvent member is owned by a ProducesSyntax, not the slice's events list. */
export function inlineEventChoices(events: unknown[], revision: string, documents: ReadonlyMap<string, string>, locate: (value: unknown) => RepairLocation): RepairChoice[] {
    const choices: RepairChoice[] = [];
    for (const value of events) {
        const item = object(value);
        if (item.kind !== 'EventSyntax' || item.member !== 'inlineEvent' || !item.parent) continue;
        const handle = object(item.handle), parent = object(item.parent);
        const source = locate(item.location);
        const subject = { revision: text(handle.revision), documentId: text(handle.documentId), path: text(handle.path) };
        if (subject.revision !== revision || parent.revision !== revision || parent.documentId !== subject.documentId ||
            subject.path !== `${text(parent.path)}/inlineEvent` || !source.path || documents.get(subject.documentId) !== source.path) continue;
        choices.push({ token: randomUUID(), code: extractInlineEvent, title: 'Extract inline event', location: source, subject });
    }
    return choices;
}

// Include syntax declarations that can lack a semantic address. This identifies picker
// entries, not rename eligibility; only the server can accept the proposed edit.
const unaddressedDeclarations = new Set([
    'EventSyntax', 'PersonaSyntax', 'AudienceSyntax', 'AvailabilitySyntax', 'RehearsalSyntax', 'SinkSyntax', 'SecretSyntax',
    'SpecificationSyntax', 'SpecificationExampleSyntax', 'SpecificationParameterSyntax', 'SpecificationCaseSyntax',
    'EventSourceSyntax', 'EventStreamSyntax', 'EventStreamIdPartSyntax', 'ProvideSyntax',
]);

function isNamedDeclaration(item: Record<string, unknown>): item is Record<string, unknown> & { name: string; kind: string } {
    return typeof item.name === 'string' && item.name.length > 0 && typeof item.kind === 'string' &&
        (item.address != null || unaddressedDeclarations.has(item.kind));
}

/** Resolves declaration choices against the document and revision that supplied their handles. */
export function renameChoices(nodes: unknown[], document: { revision: string; documentId: string; path: string }, locate: (value: unknown) => RepairLocation): RenameChoice[] {
    const choices: RenameChoice[] = [];
    for (const value of nodes) {
        const item = object(value);
        if (!isNamedDeclaration(item)) continue;
        const { name, kind } = item;
        const handle = object(item.handle), source = locate(item.location);
        if (handle.revision !== document.revision || handle.documentId !== document.documentId || source.path !== document.path) continue;
        const subject = { revision: document.revision, documentId: document.documentId, path: text(handle.path) };
        choices.push({ token: randomUUID(), code: proposeRename, title: `Rename ${name}`, location: source, subject, name, kind });
    }
    return choices;
}

export function renameProposalTarget(choice: RenameChoice) {
    return { target: choice.subject, expectedName: choice.name, eventNeverPersisted: false, formatting: 'PreserveTrivia' };
}

// A rehearsal name allows hyphens and reserves two names; every other declaration is a plain identifier.
const rehearsalName = /^[A-Za-z][A-Za-z0-9-]{0,31}$/;
const reservedRehearsalNames = new Set(['production', 'main']);

export function renameNameError(expectedName: string, newName: string, kind?: string): string | undefined {
    if (kind === 'RehearsalSyntax') {
        if (reservedRehearsalNames.has(newName.toLowerCase()) || !rehearsalName.test(newName)) {
            return `'${newName}' cannot name a rehearsal: a rehearsal name starts with a letter followed by up to 31 letters, digits or hyphens, and 'Production' and 'Main' are reserved.`;
        }
    } else if (!/^[\p{L}_][\p{L}\p{Nd}_]*$/u.test(newName)) {
        return 'Enter a non-empty identifier using letters, digits and underscores, starting with a letter or underscore.';
    }
    if (newName === expectedName) return 'The new name must differ from the current name.';
    return undefined;
}
