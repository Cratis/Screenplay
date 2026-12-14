// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { GroupSyntax } from '../Syntax/Group';
import { GroupConditionSyntax, PolicyConditionSyntax } from '../Syntax/Policies';
import { ApplicationSyntax } from '../Syntax/Structure';
import { pattern } from '../Text/patterns';
import { stringBodyPattern, unescapeString } from '../Text/StringLiteral';
import { ParserContext } from './ParserContext';
import { isExternalRole } from './RoleParser';
import { locationOf, SourceLine } from './SourceLine';

const headerPattern = pattern('^group\\s+([A-Za-z_][A-Za-z0-9_.:\\-]*)$');
const descriptionPattern = pattern(`^description\\s+"(${stringBodyPattern})"$`);

/** Parses a top-level group and its optional single-line description. */
export function parseGroup(context: ParserContext, header: SourceLine): GroupSyntax | null {
    const match = headerPattern.exec(header.content);
    const name = match?.[1] ?? '';
    if (match === null) {
        context.error(DiagnosticCodes.InvalidGroupDeclaration, `Invalid group declaration '${header.content}' - expected 'group <Name>', where a name starts with a letter or underscore followed by letters, digits, '_', '.', ':' or '-'`, locationOf(header));
    }
    let description: string | undefined;
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        description = parseDescription(context, line, name, description);
    }
    return match === null ? null : { kind: 'GroupSyntax', name, ...(description === undefined ? {} : { description }), location: locationOf(header) };
}

function parseDescription(context: ParserContext, line: SourceLine, name: string, previous: string | undefined): string | undefined {
    const match = descriptionPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidGroupDeclaration, `Unexpected '${line.content}' in group '${name}' - expected 'description "<text>"'`, locationOf(line));
        context.skipBlock(line.indent);
        return previous;
    }
    if (previous !== undefined) {
        context.error(DiagnosticCodes.InvalidGroupDeclaration, `Group '${name}' already declares a description - at most one is allowed`, locationOf(line));
    }
    const child = context.peekChild(line.indent);
    if (child !== undefined) {
        context.error(DiagnosticCodes.InvalidGroupDeclaration, "A group's description is written on one line", locationOf(child));
        context.skipBlock(line.indent);
    }
    return previous ?? unescapeString(match[1]);
}

/** Validates group declarations and the groups required by an application's policies. */
export function validateGroups(application: ApplicationSyntax, context: ParserContext): void {
    const declared = new Set<string>();
    for (const group of application.groups ?? []) {
        if (declared.has(group.name)) {
            context.error(DiagnosticCodes.DuplicateGroup, `Duplicate group '${group.name}' - declare each group once; group names compare case-sensitively`, group.location);
        }
        declared.add(group.name);
    }
    for (const policy of application.policies ?? []) {
        for (const required of requiredGroups(policy.condition)) {
            const name = required.group;
            if (!declared.has(name) && !isExternalRole(name)) {
                context.error(DiagnosticCodes.UndeclaredGroup, `Policy '${policy.name}' requires group '${name}', which is not declared - declare it with 'group ${name}', or name a group another system owns as 'prefix:name'`, required.location);
            }
        }
    }
}

function requiredGroups(condition: PolicyConditionSyntax | null): GroupConditionSyntax[] {
    if (condition === null) return [];
    switch (condition.kind) {
        case 'GroupConditionSyntax': return [condition];
        case 'NotPolicyConditionSyntax': return requiredGroups(condition.operand);
        case 'LogicalPolicyConditionSyntax': return [...requiredGroups(condition.left), ...requiredGroups(condition.right)];
        default: return [];
    }
}
