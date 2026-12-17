// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { ReadsSyntax } from '../Syntax/ReadsSyntax';
import { ParserContext } from './ParserContext';

interface ReadsAliasOwner {
    readonly subject: string;
    readonly conflictOwner: string;
    readonly names: ReadonlySet<string>;
}

/** Checks aliases in declaration order, leaving other read checks to the owning construct. */
export function validateReadsAliases(context: ParserContext, reads: readonly ReadsSyntax[], owner: ReadsAliasOwner, validateRead: (read: ReadsSyntax) => void): void {
    const seenViews = new Set<string>();
    const repeatedViews = new Set<string>();
    for (const read of reads) {
        if (seenViews.has(read.readModel)) repeatedViews.add(read.readModel);
        seenViews.add(read.readModel);
    }
    const aliases = new Set<string>();
    for (const read of reads) {
        const { alias, readModel, location } = read;
        if (alias === null) {
            if (repeatedViews.has(readModel)) context.error(DiagnosticCodes.MissingReadsAlias, `${owner.subject} reads '${readModel}' more than once; each read needs an alias`, location);
        } else {
            if (aliases.has(alias)) context.error(DiagnosticCodes.DuplicateReadsAlias, `${owner.subject} already uses reads alias '${alias}'`, location);
            aliases.add(alias);
            if (owner.names.has(alias)) context.error(DiagnosticCodes.ReadsAliasConflictsWithProperty, `Reads alias '${alias}' conflicts with ${owner.conflictOwner}`, location);
        }
        validateRead(read);
    }
}
