// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SpecificationIdentitySyntax } from '../Syntax/Specifications';
import { dotNetWhitespace, pattern } from '../Text/patterns';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';
import { withNativeWhitespace } from './SourceLineSplitter';

const header = pattern(`^given${dotNetWhitespace}+identity$`);
const member = pattern('^(subject|name|userName)\\b');
const literal = pattern(`^${dotNetWhitespace}+"(${stringBodyPattern})"$`);

export function parseGivenIdentity(context: ParserContext, line: SourceLine, previous?: SpecificationIdentitySyntax): SpecificationIdentitySyntax {
    if (previous !== undefined) {
        context.error(DiagnosticCodes.DuplicateSpecificationIdentity, "A specification has at most one 'given identity' block.", locationOf(line));
        context.skipBlock(line.indent, withNativeWhitespace);
        return previous;
    }

    const values = new Map<string, string>();
    const seen = new Set<string>();
    if (!header.test(line.nativeContent ?? line.content)) {
        context.error(DiagnosticCodes.InvalidSpecificationIdentityLiteral, "Expected a bare 'given identity' header.", locationOf(line));
        context.skipBlock(line.indent, withNativeWhitespace);
    } else {
        let child = context.peekChild(line.indent, withNativeWhitespace);
        if (child === undefined) {
            context.error(DiagnosticCodes.EmptySpecificationIdentity, "A 'given identity' block requires at least one field.", locationOf(line));
        }
        while (child !== undefined) {
            context.reader.takeSignificant(withNativeWhitespace);
            parseMember(context, child, values, seen);
            child = context.peekChild(line.indent, withNativeWhitespace);
        }
    }

    return { kind: 'SpecificationIdentitySyntax', subject: values.get('subject') ?? null, name: values.get('name') ?? null,
        userName: values.get('userName') ?? null, location: locationOf(line) };
}

function parseMember(context: ParserContext, child: SourceLine, values: Map<string, string>, seen: Set<string>): void {
    const { content } = child;
    const field = member.exec(content)?.[0];
    if (field === undefined) {
        context.error(DiagnosticCodes.UnknownSpecificationIdentityMember, "A 'given identity' block only accepts subject, name and userName.", locationOf(child));
    } else if (seen.has(field)) {
        context.error(DiagnosticCodes.DuplicateSpecificationIdentityMember, `Audit identity field '${field}' is repeated.`, locationOf(child));
    } else {
        seen.add(field);
        const value = literal.exec(content.slice(field.length));
        if (value !== null && context.peekChild(child.indent, withNativeWhitespace) === undefined) {
            values.set(field, unescapeString(value[1]));
        } else {
            context.error(DiagnosticCodes.InvalidSpecificationIdentityLiteral, `Audit identity field '${field}' requires a string literal.`, locationOf(child));
        }
    }
    context.skipBlock(child.indent, withNativeWhitespace);
}
