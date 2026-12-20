// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { eventContextRootType, eventContextTypes } from './event-context-catalog';
import type { EventContextMember } from './event-context-catalog';

/** The members of the event context itself - the first segment of every path. */
export const eventContextMembers: readonly EventContextMember[] = eventContextTypes[eventContextRootType];

/**
 * Whether a written path segment names a member. Mirrors EventContextMember.IsNamedBy in C#: a property
 * resolves camelCase or with only its first character uppercased; a function resolves by its exact name, with or
 * without parentheses.
 */
export function namesEventContextMember(member: EventContextMember, segment: string): boolean {
    if (member.kind === 'function') {
        return segment === member.name || segment === `${member.name}()`;
    }

    const declared = member.name[0].toUpperCase() + member.name.slice(1);
    return segment === declared || (segment.length > 0 && segment[0].toUpperCase() + segment.slice(1) === declared);
}

/** The outcome of resolving a path against the catalog. Mirrors EventContextPathStatus in C#. */
export type EventContextPathStatus = 'known' | 'missing' | 'unknownMember' | 'unknownSubPath' | 'belowCollection';

/** A path resolved against the catalog. Mirrors EventContextPathResolution in C#. */
export interface EventContextPathResolution {
    readonly status: EventContextPathStatus;
    readonly member?: EventContextMember;
    readonly segment?: string;
    readonly expected: readonly EventContextMember[];
}

/** Resolves a path, as written after `$eventContext.`, as EventContextCatalog.Resolve in C# does. */
export function resolveEventContextPath(path: string): EventContextPathResolution {
    let current: EventContextMember | undefined;
    let expected = eventContextMembers;
    for (const segment of path.split('.')) {
        if (segment.length === 0) {
            return { status: 'missing', member: current, expected };
        }

        if (current?.kind === 'collection') {
            return { status: 'belowCollection', member: current, segment, expected: [] };
        }

        const next = expected.find((member) => namesEventContextMember(member, segment));
        if (!next) {
            return { status: current ? 'unknownSubPath' : 'unknownMember', member: current, segment, expected };
        }

        current = next;
        expected = next.kind === 'function' ? [] : eventContextTypes[next.type] ?? [];
    }

    return { status: 'known', member: current, expected: [] };
}
