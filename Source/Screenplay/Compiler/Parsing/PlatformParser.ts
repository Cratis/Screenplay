// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { PlatformSyntax } from '../Syntax/Agents';
import { dotNetWhitespace } from '../Text/patterns';
import { locationOf, type SourceLine } from './SourceLine';
import { withNativeWhitespace } from './SourceLineSplitter';

const prefix = new RegExp(`^platform(?:${dotNetWhitespace}|:|(?![\\s\\S]))`, 'u');
const declaration = new RegExp(`^platform${dotNetWhitespace}+(standard(?:-oauth)?)(?![\\s\\S])`, 'u');

export function readPlatformDeclaration(line: SourceLine): SourceLine | undefined {
    if (!line.raw.includes('platform')) return undefined;
    const native = withNativeWhitespace(line);
    return prefix.test(native.content) ? native : undefined;
}

export function parsePlatform(line: SourceLine): PlatformSyntax | null {
    const match = declaration.exec(line.content);
    return match === null ? null : {
        kind: 'PlatformSyntax', preset: match[1] === 'standard' ? 'Standard' : 'StandardOAuth', location: locationOf(line)
    };
}
