// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// Both the groups and their members retain first appearance order, as with C# GroupBy.
export function declarationGroups<T, TKey>(entries: readonly T[], key: (entry: T) => TKey): IterableIterator<T[]> {
    const groups = new Map<TKey, T[]>();
    for (const entry of entries) {
        const name = key(entry);
        const group = groups.get(name);
        if (group === undefined) groups.set(name, [entry]);
        else group.push(entry);
    }
    return groups.values();
}
