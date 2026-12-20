// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { TriggerDataSyntax } from '../Syntax/TriggerDataSyntax';
import { pattern } from '../Text/patterns';
import { parseDescription } from './DescriptionParser';
import { isFileDirective } from './FileReferences';
import { firstWord } from './LineText';
import { ParserContext } from './ParserContext';
import { parseProperty } from './PropertyLineParser';
import { locationOf, SourceLine } from './SourceLine';

const triggerHeader = pattern('^trigger\\s+([A-Za-z_]\\w*)$');
const untypedValue = pattern('^(@?[a-z_]\\w*)$');

// Trigger values are kept as parser-owned diagnostic metadata, outside the syntax wire projection. Recognize their type spelling in
// exactly the C# data positions, without scanning descriptions, attachments, code or mapping expressions.
export function parseTriggerData(context: ParserContext, line: SourceLine): TriggerDataSyntax | undefined {
    const property = parseProperty(context, line);
    if (property !== undefined) {
        if (property.isKey) context.error(DiagnosticCodes.InvalidReadModelKey, 'The key modifier is only valid on top-level read-model properties.', property.location);
        if (property.isGenerated) context.error(DiagnosticCodes.GeneratedPropertyOutsideCommand, 'Generated properties can only be declared on commands.', property.location);
        if (property.isSubject) context.error(DiagnosticCodes.InvalidSubjectOwner, 'The subject modifier is only valid on event properties, not trigger or reaction data properties (decision 0008: one data subject per event).', property.location);
        context.triggerData.push(property);
        return { kind: 'TriggerDataSyntax', name: property.name, type: property.type, location: property.location };
    }
    const name = untypedValue.exec(line.content)?.[1];
    if (name !== undefined) return { kind: 'TriggerDataSyntax', name: name.replace(/^@/, ''), type: null, location: locationOf(line) };
    // Malformed value lines stay opaque, except for the existing optionality check.
    if (/^@?[a-z_]\w*\s+[\w.]+/.test(line.content) && /\?|\boptional\b/.test(line.content)) {
        context.error(DiagnosticCodes.InvalidTriggerData, `Invalid trigger value '${line.content}' - expected '<name>' or '<name> <Type>'`, locationOf(line));
    }
    context.skipOpaqueBlock(line.indent);
    return undefined;
}

export function parseTriggerDeclaration(context: ParserContext, header: SourceLine) {
    const location = locationOf(header);
    const name = triggerHeader.exec(header.content)?.[1];
    const untypedValues: string[] = [];
    const start = context.triggerData.length;
    if (name === undefined) {
        context.error(DiagnosticCodes.InvalidTriggerDeclaration, `Invalid trigger declaration '${header.content}' - expected 'trigger <Name>'`, location);
        context.skipBlock(header.indent);
        return { name: firstWord(header.content), location, data: [], untypedValues };
    }
    let description: string | null = null;
    for (let line = context.peekChild(header.indent); line !== undefined; line = context.peekChild(header.indent)) {
        context.reader.takeSignificant();
        if (firstWord(line.content) === 'description') {
            description = parseDescription(context, line, description, `Trigger '${name}'`);
        } else if (!isFileDirective(line)) {
            const datum = parseTriggerData(context, line);
            if (datum?.type === null) untypedValues.push(datum.name);
        }
    }
    return { name, location, data: context.triggerData.slice(start), untypedValues };
}
