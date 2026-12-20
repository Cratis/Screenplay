// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { PropertySyntax } from '../Syntax/Declarations';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { SliceSyntax } from '../Syntax/Structure';
import { ProjectionShapes } from './ProjectionShapes';
import { builtViews } from './ReadModelDeclarationValidator';
import { RefusalDeclarations } from './RefusalDeclarations';

export const queriesOf = (slice: SliceSyntax) => slice.queries;
const viewsOf = (slice: SliceSyntax) => [...new Set([
    ...slice.readModels.map(model => model.name),
    ...(dependencySourcesOf(slice).reducers ?? []).map(reducer => reducer.readModel),
    ...slice.projections.flatMap(builtViews),
])].map(name => ({ name }));

/** The authored key takes precedence over the unanimous nonempty query key shape for the same view. */
export class ReadModelKeyShapes {
    private readonly keys = new Map<string, readonly PropertySyntax[]>();
    private queryShapes?: Map<object, readonly (readonly string[])[]>;

    constructor(private readonly declarations: RefusalDeclarations, private readonly shapes: ProjectionShapes) {}

    viewKey(name: string, scope: readonly string[]): readonly PropertySyntax[] {
        const identity = JSON.stringify([...scope, name]);
        const cached = this.keys.get(identity);
        if (cached !== undefined) return cached;
        const key = this.resolveViewKey(name, scope);
        this.keys.set(identity, key);
        return key;
    }

    private resolveViewKey(name: string, scope: readonly string[]): readonly PropertySyntax[] {
        const properties = this.shapes.viewProperties(name, scope) ?? [];
        const declared = properties.filter(property => property.isKey);
        if (declared.length > 0) return declared;
        const view = this.declarations.resolveInScope(name, scope, viewsOf)?.node;
        if (view === undefined || properties.length === 0) return [];
        const shapes = (this.queryShapes ??= this.collectQueryShapes()).get(view) ?? [];
        if (shapes.length === 0 || shapes.some(shape => !sameNames(shape, shapes[0]))) return [];
        const parts = shapes[0].map(part => properties.filter(property => property.name === part));
        return parts.every(part => part.length === 1) ? parts.map(part => part[0]) : [];
    }

    private collectQueryShapes(): Map<object, string[][]> {
        const shapes = new Map<object, string[][]>();
        for (const { slice, scope } of this.declarations.slices) for (const query of slice.queries) {
            if (query.returnType.isCollection) continue;
            const names = query.by === null ? (query.byParts ?? []).map(part => part.name) : [query.by.name];
            if (names.length === 0) continue;
            const view = this.declarations.resolveInScope(query.returnType.name, scope, viewsOf)?.node;
            if (view === undefined) continue;
            const existing = shapes.get(view);
            if (existing === undefined) shapes.set(view, [names]); else existing.push(names);
        }
        return shapes;
    }
}

function sameNames(left: readonly string[], right: readonly string[]): boolean {
    const names = new Set(left);
    return names.size === new Set(right).size && right.every(name => names.has(name));
}
