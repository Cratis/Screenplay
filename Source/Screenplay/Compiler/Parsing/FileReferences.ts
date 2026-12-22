// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { pattern } from '../Text/patterns';
import { unescapeString } from '../Text/StringLiteral';
import { firstWord } from './LineText';
import { SourceLine } from './SourceLine';

const typeReferencePattern = pattern('^[A-Za-z_]\\w*(?:\\[\\])?(?:\\?|\\s+optional)?$');

const authoredPathOf = (line: SourceLine): string =>
    firstWord(line.content) === 'file' ? line.content.substring('file'.length).trim() : '';

const decodeFileReferencePath = (path: string): string =>
    path.length >= 2 && path.startsWith('"') && path.endsWith('"') ? unescapeString(path.slice(1, -1)) : path;

export const pathOf = (line: SourceLine): string => decodeFileReferencePath(authoredPathOf(line));

export const isFileDirective = (line: SourceLine): boolean => pathOf(line).length > 0;

// Among properties 'file Path' is a property named file, so only an authored path that is not type-shaped counts.
export const isFileDirectiveAmongProperties = (line: SourceLine): boolean =>
    isFileDirective(line) && !typeReferencePattern.test(authoredPathOf(line));
