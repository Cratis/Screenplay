// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { SliceSyntax } from '../Syntax/Structure';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { referenceDirectives, resolveScreen, ScopedScreen } from './ScopedScreens';

const queriesOf = (slice: SliceSyntax) => slice.queries;

/** Resolves destination screens and the queries supplying their data, including adoption-time provisions. */
export class ScreenTargetKeys {
    constructor(private readonly declarations: RefusalDeclarations, private readonly screens: readonly ScopedScreen[]) {}

    resolve(name: string, scope: readonly string[]): ScopedScreen | undefined {
        return resolveScreen(name, scope, this.screens);
    }

    *sources(entry: ScopedScreen) {
        for (const directive of referenceDirectives(entry.screen.directives)) {
            if (directive.kind === 'ScreenDataSyntax') yield { name: directive.by, query: directive.query, scope: entry.scope, need: null };
        }
        if (!entry.inSlice) yield* this.provisions(entry);
    }

    resolveQuery(name: string, scope: readonly string[]) {
        const query = this.declarations.resolveInScope(name, scope, queriesOf);
        return query === null ? null : { node: query.node, scope: this.declarations.scopeOf(query.slice) };
    }

    private *provisions(entry: ScopedScreen) {
        for (const { slice, scope } of this.declarations.slices) {
            const adoptions = (slice.usedScreens ?? []).filter(adoption => this.resolve(adoption.screen, scope)?.screen === entry.screen);
            for (const provision of adoptions.flatMap(adoption => adoption.provisions)) {
                yield { name: provision.by, query: provision.query, scope, need: provision.need };
            }
        }
    }
}
