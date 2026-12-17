// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import { dotNetWhitespace, nativePattern, pattern } from '../Text/patterns';
import { ParserContext } from './ParserContext';
import { unescapeIdentifier } from './LineText';
import { locationOf, SourceLine } from './SourceLine';

function propertyGrammar(space: string, compile: (source: string) => RegExp) {
    return {
        property: compile(`^(@?[a-z_]\\w*)${space}+([\\w.]+(?:\\[\\])?(?:\\?|${space}+optional)?)(?:${space}+(generated))?(?:${space}+(identifier))?(?:${space}+(subject))?(?:${space}+(key))?$`),
        invalidGeneratedModifiers: compile(`^@?[a-z_]\\w*${space}+[\\w.]+(?:\\[\\])?\\??${space}+((?:optional|generated|identifier|subject|key)(?:${space}+(?:optional|generated|identifier|subject|key))*)$`),
        reversedModifiers: compile(`^@?[a-z_]\\w*${space}+[\\w.]+(?:\\[\\])?${space}+identifier${space}+optional(?:${space}*=.*)?$`),
        separator: compile(`${space}+`),
    };
}

const legacyGrammar = propertyGrammar('\\s', pattern);
const nativeGrammar = propertyGrammar(dotNetWhitespace, nativePattern);

// A '<name> <Type>[[]][?] [identifier]' line, or undefined when the line does not have that shape.
export function tryParseProperty(line: SourceLine, nativeWhitespace = false): PropertySyntax | undefined {
    const content = nativeWhitespace ? line.nativeContent ?? line.content : line.content;
    const match = (nativeWhitespace ? nativeGrammar : legacyGrammar).property.exec(content);
    if (match === null) {
        return undefined;
    }
    const location = locationOf(line);
    // U+0085 is the only native separator that the legacy type-reference parser does not recognize.
    const type = nativeWhitespace ? match[2].replaceAll('\u0085', ' ') : match[2];
    return {
        kind: 'PropertySyntax',
        name: unescapeIdentifier(match[1]),
        type: parseTypeRef(type, { ...location, column: location.column + content.indexOf(match[2], match[1].length) }),
        isGenerated: match[3] !== undefined,
        nameWasEscaped: match[1].startsWith('@'),
        isIdentifier: match[4] !== undefined,
        ...(match[5] !== undefined ? { isSubject: true } : {}),
        ...(match[6] !== undefined ? { isKey: true } : {}),
        location,
    };
}

export function parseTypeRef(text: string, location: SourceLocation): TypeRefSyntax {
    const legacy = text.endsWith('?');
    const canonical = /\soptional$/.test(text);
    const isOptional = legacy || canonical;
    if (isOptional) {
        text = text.substring(0, text.length - (legacy ? 1 : 'optional'.length)).trimEnd();
    }
    const isCollection = text.endsWith('[]');
    if (isCollection) {
        text = text.substring(0, text.length - 2);
    }
    return { kind: 'TypeRefSyntax', name: text, isCollection, isOptional, location };
}

// Unlike tryParseProperty, this is only called once the owner commits to a property position.
export function parseProperty(context: ParserContext, line: SourceLine): PropertySyntax | undefined {
    const property = tryParseProperty(line);
    if (property !== undefined) {
        reportLegacyOptionalSuffix(context, property.type, line);
        if (property.isKey && (property.type.isOptional || property.type.isCollection || property.isGenerated || property.isIdentifier || property.isSubject)) {
            context.error(DiagnosticCodes.InvalidReadModelKey, 'A read-model key part must be required, not a collection, and cannot combine key with generated, identifier or subject.', locationOf(line));
        }
    } else {
        reportInvalidModifierOrder(context, line);
    }
    return property;
}

export function reportLegacyOptionalSuffix(context: ParserContext, type: TypeRefSyntax, line: SourceLine): void {
    context.claimField(line);
    const length = type.name.length + (type.isCollection ? 2 : 0);
    const offset = type.location.column - line.indent - 1 + length;
    if (type.isOptional && line.content[offset] === '?') {
        const name = type.name + (type.isCollection ? '[]' : '');
        context.information(DiagnosticCodes.LegacyOptionalSuffix, `Write '${name} optional' instead of '${name}?'.`, type.location);
    }
}

export function reportInvalidModifierOrder(context: ParserContext, line: SourceLine, nativeWhitespace = false): boolean {
    const content = nativeWhitespace ? line.nativeContent ?? line.content : line.content;
    const grammar = nativeWhitespace ? nativeGrammar : legacyGrammar;
    const modifiers = grammar.invalidGeneratedModifiers.exec(content)?.[1].split(grammar.separator) ?? [];
    if (modifiers.includes('key')) {
        context.error(DiagnosticCodes.InvalidReadModelKey, "Write 'key' once, without other modifiers: '<name> <Type> key'.", locationOf(line));
        return true;
    }
    if (modifiers.includes('subject')) {
        context.error(DiagnosticCodes.InvalidSubjectModifierOrder, "Write each modifier once in order: '<name> <Type> optional generated identifier subject'.", locationOf(line));
        return true;
    }
    if (grammar.reversedModifiers.test(content)) {
        context.error(DiagnosticCodes.InvalidOptionalModifierOrder, "Write 'optional' before 'identifier': '<name> <Type> optional identifier'.", locationOf(line));
        return true;
    }
    if (modifiers.includes('generated') || modifiers.includes('identifier')) {
        context.error(DiagnosticCodes.InvalidGeneratedModifierOrder, "Write each modifier once in order: '<name> <Type> optional generated identifier'.", locationOf(line));
        return true;
    }
    return false;
}
