// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CommandCalendarSyntax } from '../Syntax/Calendar';
import { pattern } from '../Text/patterns';
import { unescapeString } from '../Text/StringLiteral';
import { locationOf, SourceLine } from './SourceLine';

// .NET's whitespace class includes NEL and excludes BOM, unlike ECMAScript's \s.
export const queryCalendarKeyword = pattern('^calendar(?:\\p{White_Space}|$)');
// .NET regex '.' excludes only LF, unlike the ECMAScript dot, which also excludes CR, LS and PS.
const literalBodyPattern = '(?:[^"\\\\]|\\\\[^\\n])*';
const calendarPattern = pattern(`^calendar\\p{White_Space}+(?:"(${literalBodyPattern})"|from\\p{White_Space}+\\$context\\.([A-Za-z_][A-Za-z0-9_]*(?:\\.[A-Za-z_][A-Za-z0-9_]*)*))$`);

export function parseCalendarDeclaration(line: SourceLine): CommandCalendarSyntax | null {
    const match = calendarPattern.exec(line.content);
    return match === null ? null : {
        kind: 'CommandCalendarSyntax', id: match[1] === undefined ? null : unescapeString(match[1]),
        contextMember: match[2] ?? null, location: locationOf(line),
    };
}
