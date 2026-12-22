// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { Diagnostic } from '../Diagnostics/Diagnostic';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { QuerySyntax } from '../Syntax/Queries';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { isPerformedQuery } from './QueryParser';
import type { ProjectionShapes } from './ProjectionShapes';
import { referenceDirectives, type ScopedScreen } from './ScopedScreens';
import type { ScreenTargetKeys } from './ScreenTargetKeys';
import { structuralDialogBindings } from './StructuralDialogBindings';

interface LookupSite {
    readonly query: string;
    readonly by: string | null;
    readonly location: SourceLocation;
}

interface LookupScope {
    readonly screens: readonly ScopedScreen[];
    readonly shapes: ProjectionShapes;
    readonly targets: ScreenTargetKeys;
}

/** Checks the authored names used to feed screen data and form population queries. */
export function validateScreenLookups(application: ApplicationSyntax, { screens, targets, shapes }: LookupScope,
    context: ParserContext, parsedDiagnostics: readonly Diagnostic[] = []): void {
    for (const [site, scope] of lookupSites(application, screens)) {
        const { query: name, by, location } = site;
        if (by === null) continue;
        const resolved = targets.resolveQuery(name, scope);
        if (resolved === null || !needsKeyCheck(resolved.node, by)) continue;
        const type = resolved.node.returnType.name;
        const key = shapes.viewProperties(type, resolved.scope)?.filter(property => property.isKey);
        if (key?.length !== 1 || key[0].name === by) continue;
        if (reportedAt(location, context.diagnostics) || reportedAt(location, parsedDiagnostics)) continue;
        context.warning(DiagnosticCodes.UnknownScreenLookupParameter, `Lookup by '${by}' does not name an argument of query '${name}' or a key property of '${type}' - use a query parameter or the read-model key`, location);
    }
}

function needsKeyCheck(query: QuerySyntax, by: string): boolean {
    if (query.by?.name === by || query.filters.some(filter => filter.name === by)) return false;
    if ((query.byParts?.length ?? 0) > 0) return false;
    return !isPerformedQuery(query) || query.by !== null || query.filters.length > 0;
}

function reportedAt(location: SourceLocation, diagnostics: readonly Diagnostic[]): boolean {
    return diagnostics.some(({ location: other }) => other.path === location.path && other.line === location.line && other.column === location.column);
}

function* lookupSites(application: ApplicationSyntax, screens: readonly ScopedScreen[]): Generator<readonly [LookupSite, readonly string[]]> {
    for (const { screen, scope } of screens) {
        for (const data of referenceDirectives(screen.directives)) {
            if (data.kind === 'ScreenDataSyntax') yield [data, scope];
        }
    }
    for (const module of application.modules) {
        for (const { populate } of structuralDialogBindings(module).forms) {
            if (populate !== undefined) yield [populate, [module.name]];
        }
    }
}
