// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { diagnosticText } from '../Diagnostics/DiagnosticArgument';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import {
    AutoMapMode, ChildrenOrderingSyntax, ChildrenSyntax, ClearWithSyntax, CompositeKeySyntax, EventSpecSyntax, FromSyntax, JoinEventSyntax, JoinSyntax, MappingKind, MappingSyntax, NestedSyntax,
    KeyPartSyntax, KeySyntax, ProjectionBlockSyntax, ProjectionEntersOnSyntax, ProjectionSyntax, ProjectionVariantSyntax,
} from '../Syntax/Projections';
import { ExpressionSyntax } from '../Syntax/Expressions';
import { dotNetWhitespace, pattern } from '../Text/patterns';
import { parseProjectionExpression, parseProjectionPayloadPath } from './ProjectionExpressionParser';
import { validateProjectionEventScopes } from './ProjectionEventScopeValidator';
import { isFileDirective } from './FileReferences';
import { parseDescription } from './DescriptionParser';
import { isGraphProjectionHeader } from './GraphProjectionParser';
import { firstWord, splitTopLevel, unescapeIdentifier } from './LineText';
import { ParserContext } from './ParserContext';
import { locationOf, SourceLine } from './SourceLine';
import { tryParseStructuredMapping } from './StructuredBlockParser';

const header = pattern('^projection\\s+(@?[\\w.]+)\\s*(?:=>\\s*([\\w.]+))?$');
const eventSpecPattern = pattern('^(@?[\\w.]+)(?:\\s+key\\s+(.+))?$');
const updateOnlyPattern = new RegExp(`${dotNetWhitespace}+update${dotNetWhitespace}+only$`, 'u');
const joinPattern = pattern('^join\\s+(@?[\\w.]+)\\s+on\\s+(@?[\\w.]+)$');
const withPattern = pattern('^with\\s+(@?[\\w.]+)$');
const childrenPattern = pattern('^children\\s+(@?[\\w.]+)\\s+identified\\s+by\\s+(.+)$');
const nestedPattern = pattern('^nested\\s+(@?[\\w.]+)$');
const removeWithPattern = pattern('^remove\\s+with\\s+(@?[\\w.]+)(?:\\s+key\\s+(.+))?$');
const removeViaJoinPattern = pattern('^remove\\s+via\\s+join\\s+on\\s+(@?[\\w.]+)(?:\\s+key\\s+(.+))?$');
const clearWithPattern = pattern('^clear\\s+with\\s+(@?[\\w.]+)$');
const variantPattern = pattern('^variant\\s+(@?[\\w.]+)\\s*$');
const entersOnPattern = pattern('^enters\\s+on\\s+(@?[\\w.]+)(?:\\s+key\\s+(.+))?$');
const keywordMappingPattern = pattern('^(increment|decrement|count|clear|remove)\\s+(@?[$\\w.]+)$');
const setOncePattern = pattern('^set\\s+once\\s+(@?[$\\w.]+)\\s+(?:=|to)\\s+(.+)$');
const childrenOrderingPattern = pattern('^(?:insert\\s+(first|last)|sort\\s+by\\s+(@?[\\w.]+)(?:\\s+(ascending|descending))?)$');
const arithmeticPattern = pattern('^(add|subtract)\\s+(@?[$\\w.]+)\\s+by\\s+(.+?)(?:\\s+\\*\\s+(.+))?$');
const setPattern = pattern('^set\\s+(@?[$\\w.]+)\\s+(?:=|to)\\s+(.+)$');
const assignmentPattern = pattern('^(@?[$\\w.@]+)\\s*=(?!=|>)\\s*(.+)$');
const keywordMappings: Record<string, MappingKind> = {
    increment: 'IncrementMappingSyntax',
    decrement: 'DecrementMappingSyntax',
    clear: 'ClearMappingSyntax',
    remove: 'RemoveKeyMappingSyntax',
    count: 'CountMappingSyntax',
};

// Reads a projection's structure: its name, the read model it builds, the events each block consumes, the
// properties each mapping sets and where automap is turned on or off. Keys, and where a mapping takes its
// value from, are recognized and skipped.
export function parseProjection(context: ParserContext, line: SourceLine): ProjectionSyntax {
    if (isGraphProjectionHeader(line.content)) {
        context.error(DiagnosticCodes.GraphProjectionOutsideSlice, `A graph projection '${line.content}' is declared in a slice, next to its graph`, locationOf(line));
        context.skipBlock(line.indent);
        return { kind: 'ProjectionSyntax', sourceOptions: context.sourceOptions, name: firstWord(line.content), readModel: null, sequence: null, autoMap: 'Inherit', blocks: [], location: locationOf(line) };
    }
    const match = header.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidProjectionDeclaration, `Invalid projection declaration '${line.content}' - expected 'projection <Name> [=> <ReadModel>]'`, locationOf(line));
        context.skipBlock(line.indent);
        return { kind: 'ProjectionSyntax', sourceOptions: context.sourceOptions, name: firstWord(line.content), readModel: null, sequence: null, autoMap: 'Inherit', blocks: [], location: locationOf(line) };
    }
    const name = match[1];
    let sequence: string | null = null;
    let description: string | null = null;
    let autoMap: AutoMapMode = 'Inherit';
    let key: KeySyntax | null = null;
    const blocks: ProjectionBlockSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (isFileDirective(child)) {
            continue;
        }
        const keyword = firstWord(child.content);
        if (keyword === 'description') {
            description = parseDescription(context, child, description, `Projection '${name}'`);
        } else if (keyword === 'sequence') {
            sequence = child.content.substring('sequence'.length).trim();
        } else if (keyword === 'automap') {
            autoMap = recordAutoMap(context, child, autoMap, 'Enabled');
        } else if (child.content === 'no automap') {
            autoMap = recordAutoMap(context, child, autoMap, 'Disabled');
        } else if (keyword === 'key') {
            context.warning(DiagnosticCodes.UnusedProjectionKey, "A projection-level key does not route events - declare the key on each 'from' (or its events)", locationOf(child));
            if (key !== null) context.error(DiagnosticCodes.DuplicateProjectionKey, 'Duplicate key directive - a projection can only declare one key', locationOf(child));
            key = parseKey(context, child);
        } else if (keyword === 'variant') {
            blocks.push(parseVariant(context, child));
        } else {
            const block = parseBlock(context, child, false, true);
            if (block !== undefined) {
                blocks.push(block);
            }
        }
    }
    reportVariantConflicts(context, blocks, name);
    validateProjectionEventScopes(context, name, blocks);
    if (blocks.length === 0) {
        context.error(DiagnosticCodes.EmptyProjection, `Projection '${name}' must contain at least one directive`, locationOf(line));
    }
    return { kind: 'ProjectionSyntax', sourceOptions: context.sourceOptions, name, readModel: match[2] ?? null, sequence, autoMap, key, blocks, description, location: locationOf(line) };
}

function reportVariantConflicts(context: ParserContext, blocks: readonly ProjectionBlockSyntax[], name: string): void {
    // Grouped by name in the order each name first appears, as the C# parser reports them.
    const variants = blocks.filter((block): block is ProjectionVariantSyntax => block.kind === 'ProjectionVariantSyntax');
    const byName = new Map<string, ProjectionVariantSyntax[]>();
    variants.forEach(variant => byName.set(variant.name, [...(byName.get(variant.name) ?? []), variant]));
    for (const duplicate of [...byName.values()].flatMap(group => group.slice(1))) {
        context.error(DiagnosticCodes.DuplicateProjectionVariant, `Duplicate variant '${duplicate.name}' - a variant name is declared once`, duplicate.location);
    }
    const entering = new Set<string>();
    for (const entry of blocks.flatMap(block => block.kind === 'ProjectionVariantSyntax' ? block.entersOn : [])) {
        if (entry.event.length > 0 && entering.has(entry.event)) {
            context.error(DiagnosticCodes.DuplicateVariantEnteringEvent, `Entering event '${entry.event}' is claimed more than once in projection '${name}'`, entry.location);
        }
        entering.add(entry.event);
    }
}

const blockDirectives = ['from', 'every', 'all', 'join', 'children', 'nested', 'remove'];
const rootDirectives = ['description', 'file', 'sequence', 'automap', 'no automap', 'key', 'variant', ...blockDirectives];
const nestedDirectives = ['automap', 'no automap', 'clear', ...blockDirectives];

function parseBlock(context: ParserContext, line: SourceLine, nestedScope: boolean, rootScope = false): ProjectionBlockSyntax | undefined {
    const location = locationOf(line);
    const keyword = firstWord(line.content);
    switch (keyword) {
        case 'from':
            return parseFrom(context, line, rootScope);
        case 'every': {
            let includeChildren = true;
            const { autoMap, mappings } = parseMappingBlock(context, line, child => {
                if (child.content !== 'exclude children') {
                    return false;
                }
                includeChildren = false;
                return true;
            });
            return { kind: 'EverySyntax', includeChildren, autoMap, mappings, location };
        }
        case 'all': {
            let includeUnmatchedJoins = false;
            const { autoMap, mappings } = parseMappingBlock(context, line, child => {
                if (child.content !== 'include unmatched joins') {
                    return false;
                }
                if (!rootScope || includeUnmatchedJoins) {
                    context.error(DiagnosticCodes.InvalidIncludeUnmatchedJoins, "'include unmatched joins' is only valid once in an 'all' block at the root of a projection", locationOf(child));
                } else {
                    includeUnmatchedJoins = true;
                }
                return true;
            });
            return { kind: 'AllSyntax', autoMap, ...(includeUnmatchedJoins ? { includeUnmatchedJoins: true } : {}), mappings, location };
        }
        case 'join':
            return parseJoin(context, line);
        case 'children':
            return parseChildren(context, line);
        case 'insert':
        case 'sort':
            context.error(DiagnosticCodes.InvalidChildrenOrdering, `'${line.content}' orders a children collection and is only valid directly inside a 'children' block`, locationOf(line));
            context.skipBlock(line.indent);
            return undefined;
        case 'nested':
            return parseNested(context, line);
        case 'remove':
            return parseRemove(context, line);
        case 'clear':
            if (!nestedScope) {
                context.error(DiagnosticCodes.ClearWithOutsideNestedBlock, '\'clear with\' is only valid inside a nested block', location);
            }
            return parseClearWith(context, line);
        default: {
            const expected = rootScope ? rootDirectives : nestedScope ? nestedDirectives : blockDirectives;
            context.error(DiagnosticCodes.UnknownProjectionDirective, `Unexpected '${keyword}' in projection body - expected ${expected.join(', ')}${nameSuggestionSuffix(keyword, expected)}`, location);
            context.skipBlock(line.indent);
            return undefined;
        }
    }
}

function parseFrom(context: ParserContext, line: SourceLine, rootScope: boolean): FromSyntax {
    const suffix = updateOnlyPattern.exec(line.content);
    const updateOnly = suffix !== null;
    const header = updateOnly ? line.content.substring(0, suffix.index) : line.content;
    const events = parseFromEvents(context, line, header, updateOnly);
    const from: FromSyntax = { kind: 'FromSyntax', events, ...parseFromBody(context, line), ...(updateOnly ? { updateOnly: true } : {}), location: locationOf(line) };
    if (updateOnly) validateUpdateOnlyFrom(context, line, rootScope, from);
    return from;
}

function parseFromBody(context: ParserContext, line: SourceLine): Pick<FromSyntax, 'key' | 'parentKey' | 'mappings'> {
    const mappings: MappingSyntax[] = [];
    let key: KeySyntax | null = null;
    let parentKey: ExpressionSyntax | null = null;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const keyword = firstWord(child.content);
        if (keyword === 'key') {
            if (key !== null) context.error(DiagnosticCodes.DuplicateFromKey, 'Duplicate key directive - a from block can only declare one key', locationOf(child));
            key = parseKey(context, child);
        } else if (keyword === 'parent') parentKey = parseProjectionExpression(child.content.substring('parent'.length), locationOf(child), context);
        else pushMapping(context, child, mappings);
    }
    return { key, parentKey, mappings };
}

function validateUpdateOnlyFrom(context: ParserContext, line: SourceLine, rootScope: boolean, { events, key, parentKey }: FromSyntax): void {
    if (!rootScope) {
        context.error(DiagnosticCodes.UpdateOnlyOutsideProjectionRoot, "'update only' is only valid in a projection's own from handlers, not inside children or nested blocks", locationOf(line));
    } else if (events.length !== 1 || events[0].key?.kind !== 'PathExpressionSyntax' || key !== null || parentKey !== null) {
        context.error(DiagnosticCodes.InvalidUpdateOnlyHandler, "'update only' takes a single event with an inline payload key: from <Event> key <property> update only", locationOf(line));
    }
}

function parseFromEvents(context: ParserContext, line: SourceLine, header: string, updateOnly: boolean): EventSpecSyntax[] {
    const events: EventSpecSyntax[] = [];
    for (const spec of splitTopLevel(header.substring('from'.length), ',')) {
        const text = spec.trim();
        if (text.length === 0) {
            context.error(DiagnosticCodes.FromWithoutEvent, 'Expected an event type after \'from\'', locationOf(line));
            continue;
        }
        const match = eventSpecPattern.exec(text);
        if (match === null) {
            context.error(DiagnosticCodes.InvalidEventReference, `Invalid event reference '${text}'`, locationOf(line));
            continue;
        }
        const location = locationOf(line);
        const key = match[2] === undefined ? null : updateOnly
            ? parseProjectionPayloadPath(match[2], location)
            : parseProjectionExpression(match[2], location, context);
        events.push({ kind: 'EventSpecSyntax', event: unescapeIdentifier(match[1]), key, location });
    }
    return events;
}

function parseJoin(context: ParserContext, line: SourceLine): JoinSyntax {
    const match = joinPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidJoinDeclaration, `Invalid join declaration '${line.content}' - expected 'join <property> on <key>'`, locationOf(line));
        context.skipBlock(line.indent);
        return { kind: 'JoinSyntax', property: '', on: '', events: [], location: locationOf(line) };
    }
    const events: JoinEventSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const withMatch = withPattern.exec(child.content);
        if (withMatch === null) {
            context.error(DiagnosticCodes.JoinWithoutEvent, `Expected 'with <EventType>' in join block, got '${child.content}'`, locationOf(child));
            context.skipBlock(child.indent);
            continue;
        }
        const { autoMap, mappings } = parseMappingBlock(context, child);
        events.push({ kind: 'JoinEventSyntax', event: unescapeIdentifier(withMatch[1]), autoMap, mappings, location: locationOf(child) });
    }
    return { kind: 'JoinSyntax', property: unescapeIdentifier(match[1]), on: unescapeIdentifier(match[2]), events, location: locationOf(line) };
}

function parseChildren(context: ParserContext, line: SourceLine): ChildrenSyntax {
    const match = childrenPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidChildrenDeclaration, `Invalid children declaration '${line.content}' - expected 'children <collection> identified by <key>'`, locationOf(line));
        context.skipBlock(line.indent);
        return { kind: 'ChildrenSyntax', property: '', autoMap: 'Inherit', blocks: [], location: locationOf(line) };
    }
    const orderings: ChildrenOrderingSyntax[] = [];
    const identifiedBy = parseProjectionExpression(match[2], locationOf(line), context);
    const { autoMap, blocks } = parseChildBlocks(context, line, orderings);
    return {
        kind: 'ChildrenSyntax',
        property: unescapeIdentifier(match[1]),
        identifiedBy,
        autoMap,
        blocks,
        ...(orderings.length === 0 ? {} : { ordering: orderings[0] }),
        location: locationOf(line),
    };
}

function parseNested(context: ParserContext, line: SourceLine): NestedSyntax {
    const match = nestedPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidNestedDeclaration, `Invalid nested declaration '${line.content}' - expected 'nested <property>'`, locationOf(line));
        context.skipBlock(line.indent);
        return { kind: 'NestedSyntax', property: '', autoMap: 'Inherit', blocks: [], location: locationOf(line) };
    }
    const property = unescapeIdentifier(match[1]);
    const { autoMap, blocks } = parseChildBlocks(context, line);
    if (!blocks.some(block => block.kind === 'FromSyntax')) {
        context.error(DiagnosticCodes.NestedBlockWithoutFrom, `Nested block '${property}' must contain at least one 'from' directive`, locationOf(line));
    }
    return { kind: 'NestedSyntax', property, autoMap, blocks, location: locationOf(line) };
}

function parseChildBlocks(context: ParserContext, line: SourceLine, orderings?: ChildrenOrderingSyntax[]): { autoMap: AutoMapMode; blocks: ProjectionBlockSyntax[] } {
    const blocks: ProjectionBlockSyntax[] = [];
    let autoMap: AutoMapMode = 'Inherit';
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const word = firstWord(child.content);
        if (orderings !== undefined && (word === 'insert' || word === 'sort')) {
            const ordering = parseOrdering(context, child);
            if (ordering === undefined) {
                continue;
            }
            if (orderings.length > 0) {
                const first = orderings[0];
                const conflict = first.placement !== ordering.placement || first.sortBy !== ordering.sortBy || first.direction !== ordering.direction;
                context.error(
                    DiagnosticCodes.DuplicateChildrenOrdering,
                    conflict
                        ? `Children '${line.content}' declares conflicting orderings - a children block takes one 'insert first', 'insert last' or 'sort by' line`
                        : `Children '${line.content}' declares its ordering twice - a children block takes one 'insert first', 'insert last' or 'sort by' line`,
                    locationOf(child));
                continue;
            }
            orderings.push(ordering);
            continue;
        }
        if (child.content === 'automap') {
            autoMap = recordAutoMap(context, child, autoMap, 'Enabled');
            continue;
        }
        if (child.content === 'no automap') {
            autoMap = recordAutoMap(context, child, autoMap, 'Disabled');
            continue;
        }
        const block = parseBlock(context, child, true);
        if (block !== undefined) {
            blocks.push(block);
        }
    }
    return { autoMap, blocks };
}

// 'insert first', 'insert last' or 'sort by <property> [ascending|descending]' - the port of the C# ParseOrdering.
function parseOrdering(context: ParserContext, line: SourceLine): ChildrenOrderingSyntax | undefined {
    if (context.peekChild(line.indent) !== undefined) {
        context.error(DiagnosticCodes.InvalidChildrenOrdering, `Children ordering '${line.content}' takes no indented lines`, locationOf(line));
        context.skipBlock(line.indent);
    }
    const match = childrenOrderingPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidChildrenOrdering, `Invalid children ordering '${line.content}' - expected 'insert first', 'insert last' or 'sort by <property> [ascending|descending]'`, locationOf(line));
        return undefined;
    }
    if (match[1] !== undefined) {
        return { kind: 'ChildrenOrderingSyntax', placement: match[1] === 'first' ? 'Prepend' : 'Append', sortBy: null, direction: 'Ascending', location: locationOf(line) };
    }
    return { kind: 'ChildrenOrderingSyntax', placement: 'Sorted', sortBy: unescapeIdentifier(match[2]), direction: match[3] === 'descending' ? 'Descending' : 'Ascending', location: locationOf(line) };
}

function parseRemove(context: ParserContext, line: SourceLine): ProjectionBlockSyntax | undefined {
    const viaJoin = removeViaJoinPattern.exec(line.content);
    if (viaJoin !== null) {
        return { kind: 'RemoveViaJoinSyntax', event: unescapeIdentifier(viaJoin[1]), key: viaJoin[2] === undefined ? null : parseProjectionExpression(viaJoin[2], locationOf(line), context), location: locationOf(line) };
    }
    const match = removeWithPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidRemoveDeclaration, `Invalid remove declaration '${line.content}' - expected 'remove with <EventType>' or 'remove via join on <EventType>'; to delete a dictionary entry, write 'remove <target>' as a mapping line inside a from, join or every block`, locationOf(line));
        context.skipBlock(line.indent);
        return undefined;
    }
    let key = match[2] === undefined ? null : parseProjectionExpression(match[2], locationOf(line), context);
    let partsKey: CompositeKeySyntax | null = null;
    let parentKey: ExpressionSyntax | null = null;
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (firstWord(child.content) === 'parent') {
            parentKey = parseProjectionExpression(child.content.substring('parent'.length), locationOf(child), context);
        } else if (firstWord(child.content) === 'key') {
            if (key !== null || partsKey !== null) context.error(DiagnosticCodes.InvalidReadModelKeyLookup, 'A removal can only declare one key.', locationOf(child));
            const parsed = parseKey(context, child);
            if (parsed.kind === 'CompositeKeySyntax') partsKey = parsed;
            else key = parsed.expression;
        } else {
            context.error(DiagnosticCodes.UnknownRemoveDirective, `Unexpected '${child.content}' in remove block - only 'parent' or 'key' is allowed`, locationOf(child));
        }
    }
    return { kind: 'RemoveWithSyntax', event: unescapeIdentifier(match[1]), key, ...(partsKey === null ? {} : { partsKey }), parentKey, location: locationOf(line) };
}

function parseClearWith(context: ParserContext, line: SourceLine): ClearWithSyntax {
    const match = clearWithPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidClearDeclaration, `Invalid clear declaration '${line.content}' - expected 'clear with <EventType>'`, locationOf(line));
        return { kind: 'ClearWithSyntax', event: '', location: locationOf(line) };
    }
    return { kind: 'ClearWithSyntax', event: unescapeIdentifier(match[1]), location: locationOf(line) };
}

function parseVariant(context: ParserContext, line: SourceLine): ProjectionVariantSyntax {
    const match = variantPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidProjectionVariantDeclaration, `Invalid variant declaration '${line.content}' - expected 'variant <Name>'`, locationOf(line));
        context.skipBlock(line.indent);
        return { kind: 'ProjectionVariantSyntax', name: firstWord(line.content), entersOn: [], blocks: [], location: locationOf(line) };
    }
    const name = unescapeIdentifier(match[1]);
    const entersOn: ProjectionEntersOnSyntax[] = [];
    const blocks: ProjectionBlockSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        const keyword = firstWord(child.content);
        if (keyword === 'enters') {
            entersOn.push(parseEntersOn(context, child));
        } else if (keyword === 'variant') {
            context.error(DiagnosticCodes.NestedProjectionVariantNotAllowed, 'A variant cannot be declared inside another variant', locationOf(child));
            context.skipBlock(child.indent);
        } else {
            const block = parseBlock(context, child, false);
            if (block !== undefined) {
                blocks.push(block);
            }
        }
    }
    if (entersOn.length === 0) {
        context.error(DiagnosticCodes.VariantRequiresEnteringEvent, `Variant '${name}' must declare at least one 'enters on' event`, locationOf(line));
    }
    return { kind: 'ProjectionVariantSyntax', name, entersOn, blocks, location: locationOf(line) };
}

function parseEntersOn(context: ParserContext, line: SourceLine): ProjectionEntersOnSyntax {
    const match = entersOnPattern.exec(line.content);
    if (match === null) {
        context.error(DiagnosticCodes.InvalidEntersOnDeclaration, `Invalid 'enters on' declaration '${line.content}' - expected 'enters on <EventType> [key <expression>]'`, locationOf(line));
        context.skipBlock(line.indent);
        return { kind: 'ProjectionEntersOnSyntax', event: '', key: null, location: locationOf(line) };
    }
    return { kind: 'ProjectionEntersOnSyntax', event: unescapeIdentifier(match[1]), key: match[2] === undefined ? null : parseProjectionExpression(match[2], locationOf(line), context), location: locationOf(line) };
}

// A key with a body is a composite key: its parts, then a closing '}' at the key's own indent.
function parseKey(context: ParserContext, line: SourceLine): KeySyntax {
    const text = line.content.substring('key'.length).trim();
    if (context.peekChild(line.indent) === undefined) return { kind: 'ExpressionKeySyntax', expression: parseProjectionExpression(text, locationOf(line), context), location: locationOf(line) };
    if (text.endsWith('{')) context.information(DiagnosticCodes.RedundantCompositeKeyBraces, 'Write the composite key without braces; the indented parts already belong to the key.', locationOf(line));
    const parts: KeyPartSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (child.content === '}') continue;
        const match = assignmentPattern.exec(child.content);
        if (match === null) {
            if (context.sourceOptions.numericMode === 'exact') context.error(DiagnosticCodes.InvalidCompositeKeyPart, `Invalid composite key part '${child.content}' - expected '<property> = <expression>'`, locationOf(child));
            continue;
        }
        const expression = parseProjectionExpression(match[2], locationOf(child), context);
        if (context.sourceOptions.numericMode === 'exact' && text.replace(/\{$/, '').trim().length > 0 && expression.kind === 'TemplateExpressionSyntax') context.error(DiagnosticCodes.TemplateInCompositeKey, 'Template expressions are not allowed in composite keys', locationOf(child));
        parts.push({ kind: 'KeyPartSyntax', property: unescapeIdentifier(match[1]), expression, location: locationOf(child) });
    }
    const closing = context.reader.peekSignificant();
    if (closing !== undefined && closing.indent === line.indent && closing.content === '}') context.reader.takeSignificant();
    if (context.sourceOptions.numericMode === 'exact' && parts.length === 0) context.error(DiagnosticCodes.EmptyCompositeKey, 'Composite keys must contain at least one part', locationOf(line));
    return { kind: 'CompositeKeySyntax', type: text.replace(/\{$/, '').trim(), parts, location: locationOf(line) };
}

function recordAutoMap(context: ParserContext, line: SourceLine, previous: AutoMapMode, next: AutoMapMode): AutoMapMode {
    if (previous !== 'Inherit') context.warning(DiagnosticCodes.RepeatedProjectionAutoMap, 'Repeated automap directive in one block - the last setting wins', locationOf(line));
    return next;
}

// Mapping lines carry no body, so a mapping block is its direct children. The last automap setting wins;
// a line 'extra' claims is not a mapping.
function parseMappingBlock(context: ParserContext, line: SourceLine, extra: (child: SourceLine) => boolean = () => false): { autoMap: AutoMapMode; mappings: MappingSyntax[] } {
    let autoMap: AutoMapMode = 'Inherit';
    const mappings: MappingSyntax[] = [];
    for (let child = context.peekChild(line.indent); child !== undefined; child = context.peekChild(line.indent)) {
        context.reader.takeSignificant();
        if (child.content === 'automap') {
            autoMap = recordAutoMap(context, child, autoMap, 'Enabled');
        } else if (child.content === 'no automap') {
            autoMap = recordAutoMap(context, child, autoMap, 'Disabled');
        } else if (!extra(child)) {
            pushMapping(context, child, mappings);
        }
    }
    return { autoMap, mappings };
}

// One mapping line and the checks on its target - the port of the C# ParseMapping.
export function pushMapping(context: ParserContext, line: SourceLine, mappings: MappingSyntax[]): void {
    const count = mappings.length;
    pushMappingLine(context, line, mappings);
    const location = locationOf(line);
    for (const mapping of mappings.slice(count)) {
        validateDynamicKey(context, mapping.property, location);
        // Clearing a dictionary entry would keep its key with a null value; removing it is what deletes the entry.
        if (mapping.kind === 'ClearMappingSyntax' && mapping.property.includes(dynamicKeyMarker)) {
            context.error(
                DiagnosticCodes.ClearDynamicKey,
                `'clear ${mapping.property}' would keep the dictionary entry with no value - write 'remove ${mapping.property}' to delete the entry`,
                location);
        }
    }
}

const dynamicKeyMarker = '.$';
const causedByProperties = ['subject', 'name', 'userName'];

// The $eventContent and $causedBy keys of a dictionary entry - the port of the C# EventContextPathValidator.ValidateDynamicKey.
function validateDynamicKey(context: ParserContext, property: string, location: SourceLocation): void {
    const marker = property.indexOf(dynamicKeyMarker);
    if (marker < 0) return;
    const key = property.slice(marker + 1);
    const isSource = (prefix: string) => key === prefix || key.startsWith(`${prefix}.`);
    if (isSource('$eventContent')) {
        const path = key.length > '$eventContent'.length ? key.slice('$eventContent'.length + 1) : '';
        if (path.length === 0 || path.split('.').some(segment => segment.length === 0)) {
            context.error(
                DiagnosticCodes.InvalidDynamicKey,
                `'$eventContent' in '${property}' names no event property - write '<property>.$eventContent.<event property>'`,
                location);
        }
        return;
    }
    if (isSource('$causedBy')) {
        const member = key.length > '$causedBy'.length ? key.slice('$causedBy'.length + 1) : '';
        if (!causedByProperties.includes(member)) {
            context.error(
                DiagnosticCodes.InvalidDynamicKey,
                `'$causedBy' in '${property}' must name one of ${causedByProperties.join(', ')} - write '<property>.$causedBy.subject'`,
                location);
        }
    }
}

// The property one mapping line sets, and how - the port of the C# ParseMappingLine. Exact reports
// malformed mappings; Legacy keeps the existing skip behavior.
function pushMappingLine(context: ParserContext, line: SourceLine, mappings: MappingSyntax[]): void {
    const location = locationOf(line);
    // 'remove with' and 'remove via join' are block directives of the projection or children body, not mapping lines.
    if (removeWithPattern.exec(line.content) !== null || removeViaJoinPattern.exec(line.content) !== null) {
        if (context.sourceOptions.numericMode === 'exact') {
            const directive = line.content.split(' ').filter(word => word.length > 0).slice(0, 2).join(' ');
            context.error(DiagnosticCodes.InvalidProjectionMapping, `Invalid mapping '${line.content}' - '${directive}' is a block directive of the projection or children body, not a mapping line`, location, diagnosticText('text', line.content));
        }
        return;
    }
    const keyword = keywordMappingPattern.exec(line.content);
    if (keyword !== null) {
        const verb = keyword[1];
        const target = keyword[2];
        const reserved = (verb === 'clear' && target === 'with') || (verb === 'remove' && (target === 'with' || target === 'via'));
        if (!reserved) {
            const property = unescapeIdentifier(target);
            mappings.push({ kind: keywordMappings[verb], property, location });
            if (verb === 'remove' && !property.includes('.$')) {
                context.error(
                    DiagnosticCodes.RemoveKeyWithoutDynamicKey,
                    `'remove ${property}' names no dictionary entry - the target must end in a dynamic key, such as '${property}.$eventContent.<event property>'; to clear the property, write 'clear ${property}'`,
                    location);
            }
        } else if (context.sourceOptions.numericMode === 'exact') {
            context.error(DiagnosticCodes.InvalidProjectionMapping, `Invalid mapping '${line.content}' - '${verb} ${target}' is a block directive and needs an event type; to ${verb} a property named '${target}', write '${verb} @${target}'`, location, diagnosticText('text', line.content));
        }
        return;
    }
    const arithmetic = arithmeticPattern.exec(line.content);
    if (arithmetic !== null) {
        mappings.push({ kind: arithmetic[1] === 'add' ? 'AddMappingSyntax' : 'SubtractMappingSyntax', property: unescapeIdentifier(arithmetic[2]), value: parseProjectionExpression(arithmetic[3], location, context), ...(arithmetic[4] === undefined ? {} : { factor: parseProjectionExpression(arithmetic[4], location, context) }), location });
        return;
    }
    const setOnce = setOncePattern.exec(line.content);
    if (setOnce !== null) {
        mappings.push({ kind: 'SetOnceMappingSyntax', property: unescapeIdentifier(setOnce[1]), source: parseProjectionExpression(setOnce[2], location, context), location });
        return;
    }
    const assigned = setPattern.exec(line.content) ?? assignmentPattern.exec(line.content);
    if (assigned !== null) {
        mappings.push({ kind: 'SetMappingSyntax', property: unescapeIdentifier(assigned[1]), source: parseProjectionExpression(assigned[2], location, context), location });
        return;
    }
    // Structured literals exist only in exact numeric mode, written as an indented block under the property.
    const structured = context.sourceOptions.numericMode === 'exact' ? tryParseStructuredMapping(context, line) : undefined;
    if (structured !== undefined) {
        mappings.push({ kind: 'SetMappingSyntax', property: structured.property, source: structured.source, location });
    } else if (context.sourceOptions.numericMode === 'exact') {
        context.error(DiagnosticCodes.InvalidProjectionMapping, `Invalid mapping '${line.content}'`, location, diagnosticText('text', line.content));
    }
}
