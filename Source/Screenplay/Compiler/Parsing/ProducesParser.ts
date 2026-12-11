// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { CommandStreamSyntax } from '../Syntax/CommandStreamSyntax';
import { sourceStreamPattern } from '../Text/SourceStreamNames';
import { parseCommandStream } from './EventSourceParser';
import { ConditionSyntax } from '../Syntax/Conditions';
import { parseCondition } from './ConditionParser';
import { PropertySyntax, TagSyntax } from '../Syntax/Declarations';
import { ExpressionSyntax, PropertyMappingSyntax } from '../Syntax/Expressions';
import { ProducesSyntax } from '../Syntax/Reactions';
import { pattern } from '../Text/patterns';
import { parseTag } from './DeclarationParsers';
import { EventMetadataParser } from './EventMetadataParser';
import { parseClockOperand } from './ClockOperandParser';
import { parseMappingSource } from './ExpressionParser';
import { firstWord, unescapeIdentifier } from './LineText';
import { ParserContext } from './ParserContext';
import { parseOperation } from './OperationParser';
import { parseProperty } from './PropertyLineParser';
import { locationOf, SourceLine } from './SourceLine';
import { parseStructuredValue, trailingMarker, tryParseStructuredMapping } from './StructuredBlockParser';

const inlineOperationPrefix = pattern('^produces\\s+operation(?:\\s|$)');
const inlineHeader = pattern('^produces\\s+event\\s+([A-Za-z_]\\w*)(?:\\s+(generation)(?:\\s+.*)?)?$');
const plainHeader = pattern('^produces\\s+([A-Z]\\w*(?:\\.[A-Za-z_]\\w*)*)$');
const conditional = pattern('^produces\\s+when\\s+(.+)$');
const eventName = pattern('^[A-Z]\\w*(?:\\.[A-Za-z_]\\w*)*$');
const targetPattern = pattern('^for\\s+(\\S.*)$');
const mappingPattern = pattern('^(@?[\\w.]+)\\s*=(?!=|>)\\s*(.+)$');
const typedMappingPattern = pattern('^(.+?)\\s*=(?!=|>)\\s*(.+)$');
const reserved = new Set(['namespace', 'sequence', 'correlation', 'causation', 'causedBy', 'occurred']);

export function parseProduces(context: ParserContext, header: SourceLine, inCommand = false): ProducesSyntax | undefined {
    if (inlineOperationPrefix.test(header.content)) {
        if (!inCommand) {
            context.error(DiagnosticCodes.OperationOutsideCommand, 'Operations can only be produced by commands.', locationOf(header));
            context.skipOpaqueBlock(header.indent);
            return undefined;
        }
        const parsed = parseOperation(context, header, true);
        return { kind: 'ProducesSyntax', when: null, event: parsed.operation.name, targetLocation: { ...locationOf(header), column: header.indent + header.content.match(/^produces\s+operation(?:\s+|$)/)![0].length + 1 }, inlineEvent: null, inlineOperation: parsed.operation, mappings: parsed.mappings, for: null, tags: [], location: locationOf(header) };
    }
    const inline = inlineHeader.exec(header.content);
    let parent = header;
    let when: ConditionSyntax | null = null;
    let name: string;
    let targetColumn: number;
    if (inline !== null) {
        if (!inCommand) {
            context.error(DiagnosticCodes.InlineEventOutsideCommand, 'Inline events can only be declared inside commands', locationOf(header));
            context.skipOpaqueBlock(header.indent);
            return undefined;
        }
        if (inline[2] !== undefined) {
            context.error(DiagnosticCodes.InlineEventGeneration, 'Inline events are generation 1 - extract the event before declaring generations', locationOf(header));
        }
        name = inline[1];
        targetColumn = header.indent + header.content.match(/^produces\s+event\s+/)![0].length + 1;
    } else if (conditional.test(header.content)) {
        when = parseCondition(context, conditional.exec(header.content)![1], locationOf(header), { arithmetic: inCommand });
        const child = context.peekChild(header.indent);
        if (child === undefined || !eventName.test(child.content)) {
            context.error(DiagnosticCodes.ProducesWhenWithoutEvent, "Expected an event name on the line after 'produces when'", locationOf(header));
            context.skipOpaqueBlock(header.indent);
            return undefined;
        }
        context.reader.takeSignificant();
        parent = child;
        name = child.content;
        targetColumn = child.indent + 1;
    } else {
        const plain = plainHeader.exec(header.content);
        if (plain === null) {
            context.error(DiagnosticCodes.InvalidProducesDeclaration, `Invalid produces declaration '${header.content}' - expected 'produces <EventType>' or 'produces when <condition>'`, locationOf(header));
            context.skipOpaqueBlock(header.indent);
            return undefined;
        }
        name = plain[1];
        targetColumn = header.indent + header.content.match(/^produces\s+/)![0].length + 1;
    }
    const properties: PropertySyntax[] = [];
    const propertyNames = new Set<string>();
    const mappings: PropertyMappingSyntax[] = [];
    const tags: TagSyntax[] = [];
    const metadata = new EventMetadataParser(name);
    let target: ExpressionSyntax | null = null;
    let stream: CommandStreamSyntax | null = null;
    for (let line = context.peekChild(parent.indent); line !== undefined; line = context.peekChild(parent.indent)) {
        context.reader.takeSignificant();
        const keyword = firstWord(line.content);
        const location = locationOf(line);
        if (reserved.has(keyword)) {
            context.error(DiagnosticCodes.ReservedProductionMetadata, `'${keyword}' is system-assigned production metadata and cannot be supplied here`, location);
            context.skipOpaqueBlock(line.indent);
            continue;
        }
        if (inline !== null && (keyword === 'generation' || keyword === 'origin')) {
            context.error(keyword === 'generation' ? DiagnosticCodes.InlineEventGeneration : DiagnosticCodes.ReservedProductionMetadata,
                keyword === 'generation' ? 'Inline events are generation 1 - extract the event before declaring generations' : 'An inline event is local to its command and cannot declare origin', location);
            context.skipOpaqueBlock(line.indent);
            continue;
        }
        if (keyword === 'stream' && !line.content.includes('=')) {
            const route = sourceStreamPattern('^stream\\s+([A-Za-z_]\\w*\\.[A-Za-z_]\\w*)$').exec(line.content);
            if (!inCommand) {
                context.error(DiagnosticCodes.ProductionRouteOutsideCommand, 'Only command event productions can declare a stream route.', location);
                context.skipBlock(line.indent);
            } else if (stream !== null) {
                context.error(DiagnosticCodes.InvalidCommandStream, 'A production can declare at most one stream route.', location);
                context.skipBlock(line.indent);
            } else if (route === null) {
                context.error(DiagnosticCodes.InvalidCommandStream, "Expected 'stream <Source>.<Stream>'.", location);
                context.skipBlock(line.indent);
            } else {
                const typeLocation = { ...location, column: line.indent + line.content.indexOf(route[1]) + 1 };
                const candidate: PropertySyntax = { kind: 'PropertySyntax', name: 'stream', type: { kind: 'TypeRefSyntax', name: route[1], isCollection: false, isOptional: false, location: typeLocation }, isIdentifier: false, location };
                stream = parseCommandStream(context, line, candidate, false);
            }
            continue;
        }
        if (keyword === 'tag') {
            const tag = parseTag(context, line, false);
            if (tag !== undefined) tags.push(tag);
            continue;
        }
        const forMatch = targetPattern.exec(line.content);
        if (forMatch !== null) {
            if (target !== null) {
                context.error(DiagnosticCodes.DuplicateProducesTarget, `'${parent.content}' already declares where it lands - an event is appended to one event source`, location);
            } else {
                target = parseMappingSource(forMatch[1], location, context);
            }
            continue;
        }
        const match = (inline === null ? mappingPattern : typedMappingPattern).exec(line.content);
        if (match === null && inline === null) {
            const structured = tryParseStructuredMapping(context, line);
            if (structured !== undefined) {
                mappings.push(structured);
                continue;
            }
        }
        const marker = trailingMarker(line.content);
        const structured = match === null && inline !== null && !line.content.includes('=') && !['id', 'description', 'documentation'].includes(keyword) && line.content.includes(' ') && (marker !== undefined || context.peekChild(line.indent) !== undefined);
        const declaration = structured ? (marker === undefined ? line.content : line.content.substring(0, line.content.length - marker.length - 1)) : match?.[1].trimEnd();
        let property = declaration === undefined || inline === null ? undefined : parseProperty(context, { ...line, content: declaration });
        if ((match !== null || structured) && (inline === null || property !== undefined)) {
            if (property !== undefined) {
                if (property.isIdentifier) {
                    context.error(DiagnosticCodes.IdentifierOnEventProperty, `Property '${property.name}' of event '${name}' cannot be marked identifier - an event never carries its event source id`, location);
                    property = { ...property, isIdentifier: false };
                }
                const propertyName = property.name;
                if (propertyNames.has(propertyName)) {
                    context.error(DiagnosticCodes.DuplicateDeclaration, `Event '${name}' already declares property '${property.name}'`, location);
                }
                propertyNames.add(propertyName);
                properties.push(property);
            }
            mappings.push(match === null
                ? { kind: 'PropertyMappingSyntax', property: property!.name, source: parseStructuredValue(context, line, marker), location }
                : { kind: 'PropertyMappingSyntax', property: property?.name ?? unescapeIdentifier(match[1]), source: parseProductionMappingSource(context, line, match[2], inCommand), location });
        } else if (inline === null || !metadata.tryParse(context, line)) {
            context.error(DiagnosticCodes.InvalidPropertyMapping, `Invalid ${inline === null ? '' : 'inline '}property mapping '${line.content}' - expected '<property>${inline === null ? '' : ' <Type>'} = <source>'`, location, diagnosticText('text', line.content));
        }
    }
    if (parent !== header) context.skipBlock(header.indent);
    return {
        kind: 'ProducesSyntax', when, event: name, stream, targetLocation: { ...locationOf(parent), column: targetColumn }, inlineOperation: null, mappings, for: target, tags: inline === null ? tags : [], location: locationOf(header),
        inlineEvent: inline === null ? null : { kind: 'EventSyntax', name, properties, tags, generation: 1, hasGenerationMarker: false, ...metadata.value, location: locationOf(header) },
    };
}

function parseProductionMappingSource(context: ParserContext, line: SourceLine, text: string, inCommand: boolean): ExpressionSyntax {
    const location = locationOf(line);
    if (inCommand && /^(?:today|now|date)\b/.test(text)) {
        const tokens = text.trim().split(/\s+/);
        const operand = parseClockOperand(context, tokens, 0, location);
        if (operand?.expression != null) {
            if (operand.position === tokens.length) return operand.expression;
            context.error(DiagnosticCodes.InvalidPropertyMapping, `Invalid property mapping source '${text}'`, location, diagnosticText('text', text));
        }
    }
    return parseMappingSource(text, { ...location, column: line.indent + line.content.length - text.length + 1 }, context);
}
