// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

const aliases = new Map([
    ['BOOLEAN', 'Bool'], ['INTEGER', 'Int'], ['INT32', 'Int'], ['GUID', 'Uuid'],
    ['DOUBLE', 'Decimal'], ['FLOAT', 'Decimal'], ['TEXT', 'String'], ['TIMESTAMP', 'DateTime'],
]);

export function suggestName(name: string, candidates: Iterable<string>): string | undefined {
    const available = new Set(candidates);
    if (available.has(name)) return undefined;
    const uppercase = name.toUpperCase();
    const alias = aliases.get(uppercase);
    if (alias !== undefined && available.has(alias)) return alias;

    return closestName(name, uppercase, available);
}

function closestName(name: string, uppercase: string, available: ReadonlySet<string>): string | undefined {
    const [best, next] = [...available].filter(candidate => Math.abs(candidate.length - name.length) <= 2)
        .map(candidate => ({ candidate, distance: distance(uppercase, candidate.toUpperCase()) }))
        .filter(entry => entry.distance <= 2 && entry.distance * 2 < name.length)
        .sort((left, right) => left.distance - right.distance);
    return next !== undefined && best.distance === next.distance ? undefined : best?.candidate;
}

export function nameSuggestionSuffix(name: string, candidates: Iterable<string>): string {
    const suggestion = suggestName(name, candidates);
    return suggestion === undefined ? '' : `; did you mean '${suggestion}'?`;
}

function distance(left: string, right: string): number {
    let previous = Array.from({ length: right.length + 1 }, (_, index) => index);
    let current = new Array<number>(previous.length);
    for (let row = 0; row < left.length; row++) {
        current[0] = row + 1;
        for (let column = 0; column < right.length; column++) {
            current[column + 1] = Math.min(current[column] + 1, previous[column + 1] + 1,
                previous[column] + (left[row] === right[column] ? 0 : 1));
        }
        [current, previous] = [previous, current];
    }
    return previous[right.length];
}
