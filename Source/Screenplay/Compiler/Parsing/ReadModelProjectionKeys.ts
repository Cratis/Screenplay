// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { PropertySyntax, TypeRefSyntax } from '../Syntax/Declarations';
import { eventContextMembers, namesEventContextMember, resolveEventContextPath } from '../Syntax/EventContextCatalog';
import { eventContextTypes } from '../Syntax/event-context-catalog';
import { ExpressionSyntax } from '../Syntax/Expressions';
import { FromSyntax, KeySyntax, ProjectionBlockSyntax } from '../Syntax/Projections';
import { SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { ReadModelKeyShapes } from './ReadModelKeyShapes';
import { RefusalDeclarations } from './RefusalDeclarations';

export function requiredKeySource(properties: readonly PropertySyntax[], path: string, shapes: ProjectionShapes): PropertySyntax | null {
    const [name, ...rest] = path.split('.');
    const matches = properties.filter(property => property.name === name);
    if (matches.length !== 1 || matches[0].type.isOptional || matches[0].type.isCollection) return null;
    const property = matches[0];
    return rest.length === 0 ? property : requiredKeySource(shapes.types.get(property.type.name)?.properties ?? [], rest.join('.'), shapes);
}

export class ReadModelProjectionKeys {
    private readonly reported = new Set<string>();

    constructor(private readonly declarations: RefusalDeclarations, private readonly shapes: ProjectionShapes,
        private readonly keys: ReadModelKeyShapes, private readonly context: ParserContext) {}

    validate(): void {
        for (const { slice, scope } of this.declarations.slices) for (const projection of slice.projections) {
            const keys = this.keys.viewKey(projection.readModel ?? projection.name, scope);
            if (keys.length < 2) continue;
            for (const block of projection.blocks) this.checkBlock(block, keys, slice);
        }
    }

    private checkBlock(block: ProjectionBlockSyntax, keys: readonly PropertySyntax[], slice: SliceSyntax): void {
        if (block.kind === 'FromSyntax') this.checkFrom(block, keys, slice);
        else if (block.kind === 'RemoveWithSyntax') {
            this.check(keys, block.partsKey, block.key != null || block.parentKey != null, block.event, slice, block.location);
        }
    }

    private checkFrom(block: FromSyntax, keys: readonly PropertySyntax[], slice: SliceSyntax): void {
        if (block.updateOnly) {
            this.report(DiagnosticCodes.InvalidUpdateOnlyHandler, 'An update-only handler requires a single read-model identifier, not a composite identifier', block.location);
            return;
        }
        for (const event of block.events) this.check(keys, block.key, event.key != null || block.parentKey != null, event.event, slice, block.location);
    }

    private check(keys: readonly PropertySyntax[], key: KeySyntax | null | undefined, scalarOrParent: boolean,
        event: string, slice: SliceSyntax, location: SourceLocation): void {
        if (scalarOrParent || key?.kind !== 'CompositeKeySyntax') {
            this.report(DiagnosticCodes.IncompleteReadModelKey, 'A composite read-model projection requires an untyped block naming every key part.', location);
            return;
        }
        if (key.type) this.report(DiagnosticCodes.InvalidReadModelKeyLookup, 'Flat read-model key parts have no authored composite type.', key.location);
        const seen = new Set<string>();
        const sources = this.declarations.event(event, slice)?.properties ?? [];
        for (const part of key.parts) {
            const repeated = seen.has(part.property);
            seen.add(part.property);
            const targets = keys.filter(property => property.name === part.property);
            if (targets.length > 1) continue;
            if (repeated || targets.length === 0 || !this.compatible(part.expression, targets[0].type, sources)) {
                this.report(DiagnosticCodes.InvalidReadModelKeyLookup, `Projection key part '${part.property}' must name one key property exactly once and use a compatible simple expression.`, part.location);
            }
        }
        const missing = keys.filter(property => !seen.has(property.name)).map(property => property.name);
        if (missing.length > 0) this.report(DiagnosticCodes.IncompleteReadModelKey, `Projection key is missing parts: ${missing.join(', ')}.`, key.location);
    }

    private compatible(expression: ExpressionSyntax, target: TypeRefSyntax, sources: readonly PropertySyntax[]): boolean {
        if (expression.kind === 'PathExpressionSyntax') {
            const property = requiredKeySource(sources, expression.path, this.shapes);
            return property !== null && this.declarations.compatible(property.type, target) !== false;
        }
        if (expression.kind === 'EventSourceIdExpressionSyntax') return true;
        const concept = this.declarations.concepts.get(target.name);
        const enumeration = concept?.type === 'Enum' ? concept : undefined;
        const type = category(enumeration ? 'String' : concept?.type ?? target.name);
        if (expression.kind === 'EventContextExpressionSyntax') return compatibleEventContext(expression.path, type);
        if (expression.kind !== 'LiteralExpressionSyntax') return false;
        if (enumeration && !target.isCollection) return typeof expression.value === 'string' && enumeration.values.includes(expression.value);
        return compatibleLiteral(expression.value, type);
    }

    private report(code: string, message: string, location: SourceLocation): void {
        const identity = JSON.stringify([code, message, location.path, location.line, location.column]);
        if (this.reported.has(identity)) return;
        this.reported.add(identity);
        this.context.error(code, message, location);
    }
}

function compatibleEventContext(path: string, type: string): boolean {
    const resolution = resolveEventContextPath(path);
    if (resolution.status !== 'known') return false;
    const first = eventContextMembers.find(member => namesEventContextMember(member, path.split('.')[0]));
    if (first?.name === 'eventSourceId') return true;
    const member = resolution.member!;
    const underlying = eventContextTypes[member.type] ?? [];
    return category(underlying.length === 1 && underlying[0].name === 'value' ? underlying[0].type : member.type) === type;
}

const categories = new Map(Object.entries({
    string: 'text', uuid: 'uuid', guid: 'uuid', bool: 'boolean', boolean: 'boolean',
    date: 'date', datetime: 'date', datetimeoffset: 'date',
    byte: 'number', short: 'number', int: 'number', int32: 'number', int64: 'number', long: 'number',
    uint: 'number', ulong: 'number', float: 'number', double: 'number', decimal: 'number', number: 'number',
}));

function category(type: string): string {
    return categories.get(type.toLowerCase()) ?? type;
}

function compatibleLiteral(value: unknown, type: string): boolean {
    switch (type) {
        case 'text': return typeof value === 'string';
        case 'uuid': return typeof value === 'string' && compatibleGuid(value);
        case 'number': return typeof value === 'number';
        case 'boolean': return typeof value === 'boolean';
        // Invariant DateTimeOffset.TryParse accepts culture formats, partial dates and local offsets.
        // Avoid rejecting text based on the browser's different date parser; C# checks those values.
        case 'date': return typeof value === 'string';
        default: return false;
    }
}

const dashedGuid = '[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}';
const guid = new RegExp(`^(?:[0-9a-f]{32}|${dashedGuid}|\\{${dashedGuid}\\}|\\(${dashedGuid}\\))$`, 'i');
const guidHex = /^\{0x0*[\da-f]{1,8},0x0*[\da-f]{1,4},0x0*[\da-f]{1,4},\{0x0*[\da-f]{1,2}(?:,0x0*[\da-f]{1,2}){7}\}\}$/i;

function compatibleGuid(value: string): boolean {
    return guid.test(value.trim()) || guidHex.test(value.replace(/\s/g, ''));
}
