// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { PolicyConditionSyntax, RoleConditionSyntax } from '../Syntax/Policies';
import { RoleCarriesSyntax, RoleSyntax } from '../Syntax/Role';
import { ApplicationSyntax } from '../Syntax/Structure';
import { pattern } from '../Text/patterns';
import { parseDescription } from './DescriptionParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

const headerPattern = pattern('^role\\s+([A-Za-z_][A-Za-z0-9_.:\\-]*)$');
const carriesPattern = pattern('^carries\\s+([A-Za-z_][A-Za-z0-9_.:\\-]*)$');
const operatorOnlyPattern = pattern('^operator\\s+only$');

/** Whether a role name belongs to another system: it is written 'prefix:name'. The port of the C# RoleParser.IsExternal. */
export function isExternalRole(name: string): boolean {
    const colon = name.indexOf(':');
    return colon > 0 && colon < name.length - 1;
}

// The port of the C# RoleParser.Parse.
export function parseRole(context: ParserContext, header: SourceLine): RoleSyntax | null {
    const match = headerPattern.exec(header.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidRoleDeclaration, `Invalid role declaration '${header.content}' - expected 'role <Name>', where a name starts with a letter or underscore followed by letters, digits, '_', '.', ':' or '-'`, locationOf(header));
    }
    const name = match?.[1] ?? '';
    let description: string | null = null;
    let operatorOnly = false;
    const carries: RoleCarriesSyntax[] = [];
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        switch (firstWord(line.content)) {
            case 'description':
                description = parseDescription(context, line, description, `Role '${name}'`);
                break;
            case 'carries': {
                const carried = parseCarries(context, line);
                if (carried !== null) carries.push({ kind: 'RoleCarriesSyntax', role: carried, location: locationOf(line) });
                break;
            }
            case 'operator':
                operatorOnly = parseOperatorOnly(context, line, name, operatorOnly);
                break;
            default:
                context.error(DiagnosticCodes.InvalidRoleDeclaration, `Unexpected '${firstWord(line.content)}' in role '${name}' - expected description, carries or operator only`, locationOf(line));
                context.skipBlock(line.indent);
        }
    }
    if (match === null) return null;
    return {
        kind: 'RoleSyntax',
        name,
        carries,
        ...(description === null ? {} : { description }),
        ...(operatorOnly ? { operatorOnly } : {}),
        location: locationOf(header)
    };
}

function parseCarries(context: ParserContext, line: SourceLine): string | null {
    rejectChildren(context, line);
    const match = carriesPattern.exec(line.content);
    if (match !== null) return match[1];
    context.error(DiagnosticCodes.InvalidRoleDeclaration, `Invalid '${line.content}' - expected 'carries <Role>'`, locationOf(line));
    return null;
}

function parseOperatorOnly(context: ParserContext, line: SourceLine, name: string, already: boolean): boolean {
    rejectChildren(context, line);
    if (!operatorOnlyPattern.test(line.content)) {
        context.error(DiagnosticCodes.InvalidRoleDeclaration, `Invalid '${line.content}' - expected 'operator only'`, locationOf(line));
        return already;
    }
    if (already) context.error(DiagnosticCodes.InvalidRoleDeclaration, `Role '${name}' says 'operator only' more than once`, locationOf(line));
    return true;
}

function rejectChildren(context: ParserContext, line: SourceLine): void {
    const child = context.peekChild(line.indent);
    if (child === undefined) return;
    context.error(DiagnosticCodes.InvalidRoleDeclaration, `A role's '${firstWord(line.content)}' line is written on one line`, locationOf(child));
    context.skipBlock(line.indent);
}

// The port of the C# RoleValidator.Validate: the roles against each other, and the roles policies require against the declared
// roles once the application declares one.
export function validateRoles(application: ApplicationSyntax, context: ParserContext): void {
    const roles = application.roles ?? [];
    if (roles.length === 0) return;
    const declared = new Map<string, RoleSyntax>();
    for (const role of roles) {
        if (declared.has(role.name)) {
            context.error(DiagnosticCodes.DuplicateRole, `Duplicate role '${role.name}' - declare each role once; role names compare case-sensitively`, role.location);
            continue;
        }
        declared.set(role.name, role);
    }
    const isUndeclared = (name: string): boolean => !declared.has(name) && !isExternalRole(name);
    for (const role of declared.values()) {
        const path = carriedPath(role.name, name => name === role.name, declared, new Set());
        if (path !== null) {
            const cycle = [role.name, ...path].join(' -> ');
            context.error(DiagnosticCodes.RoleCarriesItself, `Role '${role.name}' carries itself (${cycle}) - a role cannot carry itself, directly or through the roles it carries`, role.location);
        }
        validateOperatorOnlyCarry(role, declared, context);
        for (const carried of role.carries.filter(carried => isUndeclared(carried.role))) {
            context.warning(DiagnosticCodes.UndeclaredRole, `Role '${role.name}' carries role '${carried.role}', which is not declared - declare it with 'role ${carried.role}', or name a role another system owns as 'prefix:name'`, carried.location);
        }
    }
    for (const policy of application.policies ?? []) {
        for (const required of requiredRoles(policy.condition ?? null).filter(required => isUndeclared(required.role))) {
            context.warning(DiagnosticCodes.UndeclaredRole, `Policy '${policy.name}' requires role '${required.role}', which is not declared - declare it with 'role ${required.role}', or name a role another system owns as 'prefix:name'`, required.location);
        }
    }
}

function validateOperatorOnlyCarry(role: RoleSyntax, declared: ReadonlyMap<string, RoleSyntax>, context: ParserContext): void {
    if (role.operatorOnly) return;
    const path = carriedPath(role.name, name => declared.get(name)?.operatorOnly === true, declared, new Set());
    if (path !== null) {
        const target = path[path.length - 1];
        context.error(DiagnosticCodes.AssignableRoleCarriesOperatorOnlyRole, `Role '${role.name}' carries operator-only role '${target}' - only an operator-only role may carry it, directly or indirectly`, role.location);
    }
}

function carriedPath(current: string, matches: (name: string) => boolean, declared: ReadonlyMap<string, RoleSyntax>, visited: Set<string>): string[] | null {
    const role = declared.get(current);
    if (role === undefined || visited.has(current)) return null;
    visited.add(current);
    for (const carried of [...new Set(role.carries.map(carried => carried.role))]) {
        if (matches(carried)) return [carried];
        const rest = carriedPath(carried, matches, declared, visited);
        if (rest !== null) return [carried, ...rest];
    }
    return null;
}

function requiredRoles(condition: PolicyConditionSyntax | null): RoleConditionSyntax[] {
    if (condition === null) return [];
    switch (condition.kind) {
        case 'RoleConditionSyntax': return [condition];
        case 'NotPolicyConditionSyntax': return requiredRoles(condition.operand);
        case 'LogicalPolicyConditionSyntax': return [...requiredRoles(condition.left), ...requiredRoles(condition.right)];
        default: return [];
    }
}
