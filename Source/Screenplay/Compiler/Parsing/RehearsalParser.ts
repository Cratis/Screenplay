// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { AuthorizeSyntax } from '../Syntax/Authorization';
import { AvailableSyntax } from '../Syntax/Availability';
import { ClaimConditionSyntax, PolicyConditionSyntax, PolicySyntax } from '../Syntax/Policies';
import { RehearsalGrantSyntax, RehearsalOverridesSyntax, RehearsalSuspensionSyntax, RehearsalSyntax } from '../Syntax/Rehearsal';
import { ApplicationSyntax, FeatureSyntax, SliceSyntax } from '../Syntax/Structure';
import { pattern } from '../Text/patterns';
import { parseAuthorize } from './AuthorizeParser';
import { addAvailabilityGate, parseAvailabilityAudiences } from './AvailabilityParser';
import { parseDescription } from './DescriptionParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

const headerPattern = pattern('^rehearsal\\s+(\\S+)$');
const namePattern = pattern('^[A-Za-z][A-Za-z0-9-]{0,31}$');
const grantsPattern = pattern('^grants\\s+([A-Za-z_]\\w*)$');
const suspendsPattern = pattern('^suspends\\s+([A-Za-z_]\\w*(?:/[A-Za-z_]\\w*)*)$');
const overridesPattern = pattern('^overrides\\s+(narrow|widen)\\s+for(?:\\s+(.*))?$');

interface RehearsalBody {
    readonly name: string;
    description: string | null;
    readonly available: AvailableSyntax[];
    authorize: AuthorizeSyntax | null;
    overrides: RehearsalOverridesSyntax | null;
    readonly grants: RehearsalGrantSyntax[];
    readonly suspends: RehearsalSuspensionSyntax[];
}

/** The names a rehearsal can never have: production is the absence of a rehearsal. Compared ignoring case. */
export const reservedRehearsalNames: ReadonlySet<string> = new Set(['production', 'main']);

/** Whether a name is a valid rehearsal name: a letter followed by up to 31 letters, digits or hyphens. */
export function isValidRehearsalName(name: string): boolean {
    return namePattern.test(name);
}

// The port of the C# RehearsalParser.Parse.
export function parseRehearsal(context: ParserContext, header: SourceLine): RehearsalSyntax | null {
    const match = headerPattern.exec(header.content);
    if (match === null) context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `Invalid rehearsal declaration '${header.content}' - expected 'rehearsal <Name>'`, locationOf(header));
    const name = match?.[1] ?? '';
    if (match !== null) validateName(context, name, locationOf(header));
    const body: RehearsalBody = { name, description: null, available: [], authorize: null, overrides: null, grants: [], suspends: [] };
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        parseBodyLine(context, line, body);
    }
    if (match === null) return null;
    return {
        kind: 'RehearsalSyntax',
        name,
        grants: body.grants,
        suspends: body.suspends,
        ...(body.description === null ? {} : { description: body.description }),
        ...(body.available.length === 0 ? {} : { available: body.available }),
        ...(body.authorize === null ? {} : { authorize: body.authorize }),
        ...(body.overrides === null ? {} : { overrides: body.overrides }),
        location: locationOf(header)
    };
}

function parseBodyLine(context: ParserContext, line: SourceLine, body: RehearsalBody): void {
    switch (firstWord(line.content)) {
        case 'description':
            body.description = parseDescription(context, line, body.description, `Rehearsal '${body.name}'`);
            break;
        case 'available':
            addAvailabilityGate(context, line, body.available);
            break;
        case 'authorize':
            body.authorize = parseSingle(context, line, body.authorize, () => parseRehearsalAuthorize(context, line, `rehearsal '${body.name}'`));
            break;
        case 'overrides':
            body.overrides = parseSingle(context, line, body.overrides, () => parseOverrides(context, line, body.name));
            break;
        case 'grants': {
            const audience = parseLine(context, line, grantsPattern, 'grants <Audience>');
            if (audience !== null) body.grants.push({ kind: 'RehearsalGrantSyntax', audience, location: locationOf(line) });
            break;
        }
        case 'suspends': {
            const path = parseLine(context, line, suspendsPattern, 'suspends <Module>[/<Feature>[/<Slice>]]');
            if (path !== null) body.suspends.push({ kind: 'RehearsalSuspensionSyntax', path, location: locationOf(line) });
            break;
        }
        default:
            context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `Unexpected '${firstWord(line.content)}' in rehearsal '${body.name}' - expected description, available, authorize, overrides, grants or suspends`, locationOf(line));
            context.skipBlock(line.indent);
    }
}

function parseSingle<T>(context: ParserContext, line: SourceLine, previous: T | null, parse: () => T | null): T | null {
    if (previous === null) return parse();
    context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `A rehearsal has one '${firstWord(line.content)}' line`, locationOf(line));
    context.skipBlock(line.indent);
    return previous;
}

function parseRehearsalAuthorize(context: ParserContext, line: SourceLine, owner: string): AuthorizeSyntax | null {
    const authorize = parseAuthorize(context, line);
    if (authorize === null || (authorize.requirement.kind === 'PolicyReferenceSyntax' && authorize.mappings === undefined)) return authorize;
    context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `The 'authorize' of ${owner} names one declared policy - write 'authorize <Policy>'`, locationOf(line));
    return null;
}

function parseOverrides(context: ParserContext, line: SourceLine, name: string): RehearsalOverridesSyntax | null {
    const match = overridesPattern.exec(line.content);
    const available = match === null ? null : parseAvailabilityAudiences(context, match[2] ?? '', locationOf(line));
    if (match === null) {
        context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `Invalid '${line.content}' - expected 'overrides narrow|widen for <Audience> [and|or <Audience> ...]'`, locationOf(line));
    }
    let authorize: AuthorizeSyntax | null = null;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const current = child;
        if (firstWord(current.content) === 'authorize') {
            authorize = parseSingle(context, current, authorize, () => parseRehearsalAuthorize(context, current, `the overrides of rehearsal '${name}'`));
            continue;
        }
        context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `Unexpected '${firstWord(current.content)}' under the overrides of rehearsal '${name}' - expected authorize`, locationOf(current));
        context.skipBlock(current.indent);
    }
    if (match === null || available === null) return null;
    return {
        kind: 'RehearsalOverridesSyntax',
        permission: match[1] === 'widen' ? 'Widen' : 'Narrow',
        available,
        ...(authorize === null ? {} : { authorize }),
        location: locationOf(line)
    };
}

// The port of the C# RehearsalValidator.Validate: the rehearsals against each other, the audiences and parts their presets name,
// and the rehearsals system settings name.
export function validateRehearsals(application: ApplicationSyntax, context: ParserContext): void {
    const declared = new Set<string>();
    const audiences = new Set((application.audiences ?? []).map(audience => audience.name));
    const policies = new Map<string, PolicySyntax>();
    for (const policy of application.policies ?? []) if (!policies.has(policy.name)) policies.set(policy.name, policy);
    for (const rehearsal of application.rehearsals ?? []) {
        validateAccess(rehearsal, policies, context);
        const key = rehearsal.name.toLowerCase();
        if (declared.has(key)) context.error(DiagnosticCodes.DuplicateRehearsal, `Duplicate rehearsal '${rehearsal.name}' - declare each rehearsal once; rehearsal names compare ignoring case`, rehearsal.location);
        declared.add(key);
        for (const grant of rehearsal.grants.filter(grant => !audiences.has(grant.audience))) {
            context.error(DiagnosticCodes.UnknownRehearsalAudience, `Rehearsal '${rehearsal.name}' grants audience '${grant.audience}', which is not declared - declare it with 'audience ${grant.audience}'`, grant.location);
        }
        for (const suspension of rehearsal.suspends.filter(suspension => !partExists(application, suspension.path))) {
            context.error(DiagnosticCodes.UnknownRehearsalPart, `Rehearsal '${rehearsal.name}' suspends '${suspension.path}', which names no module, feature or slice - write the path as Module, Module/Feature or Module/Feature/Slice`, suspension.location);
        }
    }
    validateSettings(application, declared, context);
}

function validateAccess(rehearsal: RehearsalSyntax, policies: ReadonlyMap<string, PolicySyntax>, context: ParserContext): void {
    if ((rehearsal.available ?? []).length === 0 && (rehearsal.authorize ?? null) === null) {
        context.information(DiagnosticCodes.RehearsalNotSelectable, `Rehearsal '${rehearsal.name}' declares neither 'available' nor 'authorize', so nobody may select it outside Development - add 'available for <Audience>' or 'authorize <Policy>'`, rehearsal.location);
    }
    validatePolicy(rehearsal.name, rehearsal.authorize ?? null, policies, context);
    validatePolicy(rehearsal.name, rehearsal.overrides?.authorize ?? null, policies, context);
}

function validatePolicy(rehearsal: string, authorize: AuthorizeSyntax | null, policies: ReadonlyMap<string, PolicySyntax>, context: ParserContext): void {
    if (authorize === null || authorize.requirement.kind !== 'PolicyReferenceSyntax') return;
    const reference = authorize.requirement;
    const policy = policies.get(reference.name);
    if (policy === undefined) {
        context.error(DiagnosticCodes.UnknownRehearsalPolicy, `Rehearsal '${rehearsal}' authorizes with policy '${reference.name}', which is not declared - declare it with 'policy ${reference.name}'`, reference.location);
    } else if ((policy.inputs ?? []).length > 0 || (policy.reads ?? []).length > 0) {
        context.error(DiagnosticCodes.RehearsalPolicyRequiresArtifact, `Rehearsal '${rehearsal}' authorizes with policy '${reference.name}', which declares inputs or reads that only a command or query can supply - name a policy over the caller alone`, reference.location);
    } else if (requiresCommandOrQuery(policy.condition)) {
        context.error(DiagnosticCodes.RehearsalPolicyRequiresCommandOrQuery, `Rehearsal '${rehearsal}' authorizes with policy '${reference.name}', whose condition needs a subject, artifact or recorded state that only a command or query can supply - name a policy over the caller alone`, reference.location);
    }
}

function requiresCommandOrQuery(condition: PolicyConditionSyntax | null): boolean {
    switch (condition?.kind) {
        case 'ClaimConditionSyntax': return claimNeedsArtifact(condition);
        case 'StateConditionSyntax': return true;
        case 'NotPolicyConditionSyntax': return requiresCommandOrQuery(condition.operand);
        case 'LogicalPolicyConditionSyntax': return requiresCommandOrQuery(condition.left) || requiresCommandOrQuery(condition.right);
        default: return false;
    }
}

function claimNeedsArtifact(condition: ClaimConditionSyntax): boolean {
    return condition.matchesSubject || condition.matches?.kind === 'PathExpressionSyntax';
}

function validateSettings(application: ApplicationSyntax, declared: ReadonlySet<string>, context: ParserContext): void {
    for (const system of application.systems ?? []) {
        for (const setting of (system.settings ?? []).filter(setting => setting.rehearsal !== undefined && !declared.has(setting.rehearsal.toLowerCase()))) {
            context.error(DiagnosticCodes.UnknownRehearsal, `System '${system.name}' setting '${setting.name}' is given a value in rehearsal '${setting.rehearsal}', which is not declared - declare it with 'rehearsal ${setting.rehearsal}'`, setting.location);
        }
    }
}

/** Whether a '/'-separated part path names a module, feature or slice of an application. The port of the C# RehearsalParts.Exists. */
export function partExists(application: ApplicationSyntax, path: string): boolean {
    const segments = path.split('/');
    return application.modules.some(module => module.name === segments[0] && existsIn(module.features, [], segments.slice(1)));
}

function existsIn(features: readonly FeatureSyntax[], slices: readonly SliceSyntax[], segments: readonly string[]): boolean {
    if (segments.length === 0) return true;
    const name = segments[0];
    if (segments.length === 1 && slices.some(slice => slice.name === name)) return true;
    return features.some(feature => feature.name === name && existsIn(feature.features, feature.slices, segments.slice(1)));
}

function validateName(context: ParserContext, name: string, location: SourceLocation): void {
    if (reservedRehearsalNames.has(name.toLowerCase())) {
        context.error(DiagnosticCodes.ReservedRehearsalName, `'${name}' cannot be a rehearsal - production is where no rehearsal is selected, so 'Production' and 'Main' are reserved`, location);
    } else if (!isValidRehearsalName(name)) {
        context.error(DiagnosticCodes.InvalidRehearsalName, `Invalid rehearsal name '${name}' - a rehearsal name starts with a letter followed by up to 31 letters, digits or hyphens`, location);
    }
}

function parseLine(context: ParserContext, line: SourceLine, linePattern: RegExp, expected: string): string | null {
    const child = context.peekChild(line.indent);
    if (child !== undefined) {
        context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `A rehearsal's '${firstWord(line.content)}' line is written on one line`, locationOf(child));
        context.skipBlock(line.indent);
    }
    const match = linePattern.exec(line.content);
    if (match !== null) return match[1];
    context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `Invalid '${line.content}' - expected '${expected}'`, locationOf(line));
    return null;
}
