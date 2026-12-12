// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { DependencyOverlay } from './DependencyOverlay';
import type { PackedDependencyOverlay } from './PackedDependencyOverlay';

/** Packs an overlay for the wire: board ids are written once and every list and link refers to them by index. The order of everything is kept. */
export function packDependencyOverlay(overlay: DependencyOverlay): PackedDependencyOverlay {
    const ids: string[] = [];
    const indexes = new Map<string, number>();
    const indexOf = (id: string) => {
        let index = indexes.get(id);
        if (index === undefined) {
            index = ids.length;
            ids.push(id);
            indexes.set(id, index);
        }
        return index;
    };
    const scopes = overlay.scopes.map(scope => ({
        id: indexOf(scope.id),
        kind: scope.kind,
        selected: scope.selected.map(indexOf),
        dependencies: scope.dependencies.map(indexOf),
        dependants: scope.dependants.map(indexOf),
        ancestors: scope.ancestors.map(indexOf),
        links: scope.links.flatMap(link => [indexOf(link.from), indexOf(link.to), link.crossing ? 1 : 0]),
    }));
    return { ids, scopes };
}
