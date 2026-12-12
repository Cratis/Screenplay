// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * One scope of a packed overlay. Every id is an index into the overlay's id table; each link is three
 * numbers in a flat list: the index of its consumer, the index of its producer and 1 when it crosses the scope.
 */
export interface PackedDependencyOverlayScope {
    readonly id: number;
    readonly kind: 'slice' | 'feature' | 'module';
    readonly selected: readonly number[];
    readonly dependencies: readonly number[];
    readonly dependants: readonly number[];
    readonly ancestors: readonly number[];
    readonly links: readonly number[];
}

/** A dependency overlay in its wire form: each board id appears once, in a table, and everything else refers to it by index. */
export interface PackedDependencyOverlay {
    readonly ids: readonly string[];
    readonly scopes: readonly PackedDependencyOverlayScope[];
}
