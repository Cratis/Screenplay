// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import {
    eventContextMembers as members,
    eventContextPaths as paths,
    eventContextTypes,
    namesEventContextMember as namesMember,
    resolveEventContextPath as resolvePath,
} from '@cratis/screenplay-compiler';

// Declare the public shapes locally so the packed editor declarations don't depend on the private compiler.
export interface EventContextMember {
    readonly name: string;
    readonly type: string;
    readonly kind: 'value' | 'composite' | 'collection' | 'function';
    readonly description: string;
}

export interface EventContextPath extends EventContextMember {
    readonly path: string;
}

export const eventContextPaths: readonly EventContextPath[] = paths;
export const eventContextMembers: readonly EventContextMember[] = members;
export const namesEventContextMember: (member: EventContextMember, segment: string) => boolean = namesMember;

/**
 * The members that may follow the given segments after `$eventContext.`, or undefined when the segments do not
 * resolve or stop at a collection or function, below which nothing is addressable.
 */
export function eventContextMembersAfter(segments: readonly string[]): readonly EventContextMember[] | undefined {
    let members = eventContextMembers;
    for (const segment of segments) {
        const member = members.find((candidate) => namesEventContextMember(candidate, segment));
        if (!member || member.kind === 'collection' || member.kind === 'function') {
            return undefined;
        }

        members = eventContextTypes[member.type] ?? [];
    }

    return members;
}

/** The member the given segments name, or undefined when they do not resolve. */
export function eventContextMemberAt(segments: readonly string[]): EventContextMember | undefined {
    if (segments.length === 0) {
        return undefined;
    }

    const members = eventContextMembersAfter(segments.slice(0, -1));
    return members?.find((member) => namesEventContextMember(member, segments[segments.length - 1]));
}

/** The outcome of resolving a path against the catalog. Mirrors EventContextPathStatus in the compiler. */
export type EventContextPathStatus = 'known' | 'missing' | 'unknownMember' | 'unknownSubPath' | 'belowCollection';

/** A path resolved against the catalog. Mirrors EventContextPathResolution in the compiler. */
export interface EventContextPathResolution {
    readonly status: EventContextPathStatus;
    readonly member?: EventContextMember;
    readonly segment?: string;
    readonly expected: readonly EventContextMember[];
}

export const resolveEventContextPath: (path: string) => EventContextPathResolution = resolvePath;

/** Markdown describing $eventContext and its members, for hovers. */
export function describeEventContext(): string {
    return [
        '**$eventContext**',
        '',
        'Metadata about the event being projected. Paths are checked against the event-context catalog; `causation` and `tags` are collections and cannot be addressed below.',
        '',
        '**Members:**',
        ...eventContextMembers.map((member) => `- \`${member.name}\` (${member.type}) - ${member.description}`),
    ].join('\n');
}

/** Markdown describing one member of the event context, for hovers. */
export function describeEventContextMember(path: string, member: EventContextMember): string {
    const below = member.kind === 'collection' || member.kind === 'function' ? [] : eventContextTypes[member.type] ?? [];
    const lines = [`**$eventContext.${path}**: \`${member.type}\``, '', member.description];
    if (below.length > 0) {
        lines.push('', `**Members:** ${below.map((child) => `\`${child.name}\``).join(', ')}`);
    }

    return lines.join('\n');
}
