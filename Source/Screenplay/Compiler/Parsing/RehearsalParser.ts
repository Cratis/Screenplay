// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { RehearsalGrantSyntax, RehearsalSuspensionSyntax, RehearsalSyntax } from '../Syntax/Rehearsal';
import { ApplicationSyntax, FeatureSyntax, SliceSyntax } from '../Syntax/Structure';
import { pattern } from '../Text/patterns';
import { parseDescription } from './DescriptionParser';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';

const headerPattern = pattern('^rehearsal\\s+(\\S+)$');
const namePattern = pattern('^[A-Za-z][A-Za-z0-9-]{0,31}$');
const grantsPattern = pattern('^grants\\s+([A-Za-z_]\\w*)$');
const suspendsPattern = pattern('^suspends\\s+([A-Za-z_]\\w*(?:/[A-Za-z_]\\w*)*)$');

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
    let description: string | null = null;
    const grants: RehearsalGrantSyntax[] = [];
    const suspends: RehearsalSuspensionSyntax[] = [];
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        switch (firstWord(line.content)) {
            case 'description':
                description = parseDescription(context, line, description, `Rehearsal '${name}'`);
                break;
            case 'grants': {
                const audience = parseLine(context, line, grantsPattern, 'grants <Audience>');
                if (audience !== null) grants.push({ kind: 'RehearsalGrantSyntax', audience, location: locationOf(line) });
                break;
            }
            case 'suspends': {
                const path = parseLine(context, line, suspendsPattern, 'suspends <Module>[/<Feature>[/<Slice>]]');
                if (path !== null) suspends.push({ kind: 'RehearsalSuspensionSyntax', path, location: locationOf(line) });
                break;
            }
            default:
                context.error(DiagnosticCodes.InvalidRehearsalDeclaration, `Unexpected '${firstWord(line.content)}' in rehearsal '${name}' - expected description, grants or suspends`, locationOf(line));
                context.skipBlock(line.indent);
        }
    }
    return match === null ? null : { kind: 'RehearsalSyntax', name, grants, suspends, ...(description === null ? {} : { description }), location: locationOf(header) };
}

// The port of the C# RehearsalValidator.Validate: the rehearsals against each other, the audiences and parts their presets name,
// and the rehearsals system settings name.
export function validateRehearsals(application: ApplicationSyntax, context: ParserContext): void {
    const declared = new Set<string>();
    const audiences = new Set((application.audiences ?? []).map(audience => audience.name));
    for (const rehearsal of application.rehearsals ?? []) {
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
