// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { DependencyOverlay, DependencyOverlayLink } from './DependencyOverlay';
import type { PackedDependencyOverlay } from './PackedDependencyOverlay';

/** The overlay a packed overlay stands for; the inverse of packing. */
export function unpackDependencyOverlay(packed: PackedDependencyOverlay): DependencyOverlay {
    const idAt = (index: number) => packed.ids[index];
    return {
        scopes: packed.scopes.map(scope => {
            const links: DependencyOverlayLink[] = [];
            for (let at = 0; at + 2 < scope.links.length; at += 3) {
                links.push({ from: idAt(scope.links[at]), to: idAt(scope.links[at + 1]), crossing: scope.links[at + 2] === 1 });
            }
            return {
                id: idAt(scope.id),
                kind: scope.kind,
                selected: scope.selected.map(idAt),
                dependencies: scope.dependencies.map(idAt),
                dependants: scope.dependants.map(idAt),
                ancestors: scope.ancestors.map(idAt),
                links,
            };
        }),
    };
}
