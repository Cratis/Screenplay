// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { PropertySyntax } from '../Syntax/Declarations';
import { AutoMapMode, ChildrenSyntax, EverySyntax, JoinEventSyntax, MappingSyntax, NestedSyntax, ProjectionBlockSyntax, ProjectionSyntax } from '../Syntax/Projections';
import { SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { RefusalDeclarations } from './RefusalDeclarations';

const root = (path: string): string => path.split('.')[0];
const enabled = (mode: AutoMapMode, inherited: boolean): boolean => mode === 'Inherit' ? inherited : mode === 'Enabled';
type Properties = readonly PropertySyntax[];

interface ProjectionScope {
    readonly properties: Properties | null;
    readonly autoMap: boolean;
    readonly inherited: readonly EverySyntax[];
}

export function validateProjectionCompleteness(declarations: RefusalDeclarations, shapes: ProjectionShapes, context: ParserContext): void {
    for (const { slice, scope } of declarations.slices) {
        const coverage = new ProjectionCoverage(shapes, context, new EventCoverage(declarations, slice));
        for (const projection of slice.projections) coverage.validate(projection, scope);
    }
}

class ProjectionCoverage {
    constructor(readonly shapes: ProjectionShapes, readonly context: ParserContext, readonly events: EventCoverage) {}

    validate(projection: ProjectionSyntax, scope: readonly string[]): void {
        const shared = projection.blocks.filter(block => block.kind !== 'ProjectionVariantSyntax');
        const variants = projection.blocks.filter(block => block.kind === 'ProjectionVariantSyntax');
        const walk = (name: string, blocks: readonly ProjectionBlockSyntax[]) => this.walk(blocks, {
            properties: this.shapes.viewProperties(name, scope), autoMap: enabled(projection.autoMap, true), inherited: [],
        });
        if (variants.length === 0) walk(projection.readModel ?? projection.name, shared);
        for (const variant of variants) walk(variant.name, [...shared, ...variant.blocks]);
    }

    walk(blocks: readonly ProjectionBlockSyntax[], scope: ProjectionScope): void {
        const inherited = [...scope.inherited, ...blocks.filter((block): block is EverySyntax => block.kind === 'EverySyntax' && block.includeChildren)];
        for (const block of blocks) {
            if (block.kind === 'ChildrenSyntax' || block.kind === 'NestedSyntax') this.validateElement(block, { ...scope, inherited });
        }
    }

    validateElement(block: ChildrenSyntax | NestedSyntax, scope: ProjectionScope): void {
        const field = this.shapes.property(scope.properties, block.property).value;
        if (field === null) return;
        const element = this.shapes.types.get(field.type.name)?.properties;
        if (element === undefined) return;
        const childScope = { ...scope, properties: element, autoMap: enabled(block.autoMap, scope.autoMap) };
        const covered = this.events.covered(block, element, childScope);
        if (covered !== null) this.reportMissingFields(block, field.type.name, element, covered);
        this.walk(block.blocks, childScope);
    }

    reportMissingFields(block: ChildrenSyntax | NestedSyntax, element: string, fields: Properties, covered: Set<string>): void {
        if (block.kind === 'ChildrenSyntax' && block.identifiedBy?.kind === 'PathExpressionSyntax') covered.add(root(block.identifiedBy.path));
        const note = block.kind === 'NestedSyntax' && block.blocks.some(child => child.kind === 'JoinSyntax')
            ? " (Chronicle does not currently apply joins inside 'nested' blocks; Cratis/Chronicle#4125)" : '';
        for (const missing of fields.filter(property => !covered.has(property.name))) {
            this.context.error(DiagnosticCodes.UnpopulatedProjectionField, `Projection block '${block.property}' never populates field '${missing.name}' of element type '${element}'${note}`, block.location);
        }
    }
}

class EventCoverage {
    constructor(readonly declarations: RefusalDeclarations, readonly slice: SliceSyntax) {}

    // Unknown payloads (and automapping all events) cannot prove a field is never written.
    covered(element: ChildrenSyntax | NestedSyntax, fields: Properties, scope: ProjectionScope): Set<string> | null {
        const every = [...scope.inherited, ...element.blocks.filter(block => block.kind === 'EverySyntax')];
        const mapped = new Set(every.flatMap(block => targets(block.mappings)));
        const fromAutoMap = scope.autoMap || every.some(item => enabled(item.autoMap, scope.autoMap));
        const addAutoMapped = (event: string, mappings: readonly MappingSyntax[] = []) => this.addAutoMapped(fields, mapped, event, mappings);
        for (const block of element.blocks) {
            switch (block.kind) {
                case 'FromSyntax':
                    targets(block.mappings).forEach(target => mapped.add(target));
                    if (fromAutoMap && !block.events.every(event => addAutoMapped(event.event))) return null;
                    break;
                case 'AllSyntax':
                    if (enabled(block.autoMap, scope.autoMap)) return null;
                    targets(block.mappings).forEach(target => mapped.add(target));
                    break;
                case 'JoinSyntax':
                    if (element.kind === 'ChildrenSyntax' && !coverJoins(block.events, scope.autoMap, mapped, addAutoMapped)) return null;
                    break;
                case 'ChildrenSyntax':
                case 'NestedSyntax':
                    mapped.add(root(block.property));
                    break;
            }
        }
        return mapped;
    }

    addAutoMapped(fields: Properties, mapped: Set<string>, name: string, mappings: readonly MappingSyntax[]): boolean {
        const event = this.declarations.event(name, this.slice);
        if (event === null) return false;
        const excludedTargets = new Set(mappings.map(mapping => mapping.property.split('.').at(-1)!.toUpperCase()));
        const excludedSources = new Set(mappings.flatMap(mapping => mapping.kind === 'SetMappingSyntax' && mapping.source?.kind === 'PathExpressionSyntax' ? [mapping.source.path.toUpperCase()] : []));
        const candidates = event.properties.filter(source => !excludedSources.has(source.name.toUpperCase()));
        for (const field of fields.filter(field => !excludedTargets.has(field.name.toUpperCase()))) {
            if (candidates.some(source => this.matches(source, field))) mapped.add(field.name);
        }
        return true;
    }

    matches(source: PropertySyntax, field: PropertySyntax): boolean {
        return source.name === field.name && this.declarations.compatible(source.type, field.type) !== false;
    }
}

const targets = (mappings: readonly MappingSyntax[]): string[] => mappings.map(mapping => root(mapping.property));

function coverJoins(events: readonly JoinEventSyntax[], autoMap: boolean, mapped: Set<string>, addAutoMapped: (event: string, mappings: readonly MappingSyntax[]) => boolean): boolean {
    for (const event of events) {
        targets(event.mappings).forEach(target => mapped.add(target));
        if (enabled(event.autoMap, autoMap) && !addAutoMapped(event.event, event.mappings)) return false;
    }
    return true;
}

function sharedMappings(block: ProjectionBlockSyntax): readonly MappingSyntax[] {
    switch (block.kind) {
        case 'FromSyntax':
        case 'EverySyntax':
        case 'AllSyntax': return block.mappings;
        case 'JoinSyntax': return block.events.flatMap(event => event.mappings);
        default: return [];
    }
}

export function validateProjectionVariants(declarations: RefusalDeclarations, shapes: ProjectionShapes, context: ParserContext): void {
    const validate = (projection: ProjectionSyntax, scope: readonly string[]) => {
        const shared = projection.blocks.flatMap(sharedMappings);
        for (const variant of projection.blocks.filter(block => block.kind === 'ProjectionVariantSyntax')) {
            const properties = shapes.viewProperties(variant.name, scope);
            for (const mapping of shared.filter(mapping => shapes.property(properties, mapping.property).missing)) {
                context.error(DiagnosticCodes.GlobalHandlerPropertyNotOnVariant, `Shared handler maps '${mapping.property}', which variant '${variant.name}' does not declare`, mapping.location);
            }
        }
    };
    for (const { slice, scope } of declarations.slices) slice.projections.forEach(projection => validate(projection, scope));
}
