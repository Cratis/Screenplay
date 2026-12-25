// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { QueryComputedFieldSyntax } from '../Syntax/Queries';
import { dotNetWhitespace, nativePattern } from '../Text/patterns';
import type { ParserContext } from './ParserContext';
import { locationOf, type SourceLine } from './SourceLine';

const ws = dotNetWhitespace;
const declaration = nativePattern(`^compute${ws}+([a-z_]\\w*)${ws}*=${ws}*days${ws}+from${ws}+([A-Za-z_]\\w*)${ws}+to${ws}+([A-Za-z_]\\w*)$`);

export const computedQueryShape = 'A computed query field needs a declarative read-model collection query or a keyed query with an optional result';

export function parseQueryComputedField(context: ParserContext, line: SourceLine): QueryComputedFieldSyntax | undefined {
    const match = declaration.exec(line.content);
    const hasBody = context.peekChild(line.indent) !== undefined;
    context.skipBlock(line.indent);
    if (match === null || hasBody) {
        context.error(DiagnosticCodes.InvalidQueryComputedField, "Expected 'compute <field> = days from <date> to <date>' without an indented body", locationOf(line));
        return undefined;
    }
    return { kind: 'QueryComputedFieldSyntax', field: match[1], from: match[2], to: match[3], location: locationOf(line) };
}
