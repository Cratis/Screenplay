// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { AuthoringProductionKind, AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { EventSyntax } from '../Syntax/Declarations';
import { MappingSyntax, ProjectionBlockSyntax } from '../Syntax/Projections';
import { PathExpressionSyntax } from '../Syntax/Expressions';
import { ApplicationSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { projectionShapes } from './ProjectionShapes';

export function reportDateTimeTemplateHole(context: ParserContext, location: SourceLocation): void {
    context.error(DiagnosticCodes.ProjectionTemplatePartNotAdmitted, 'Date-time values are not portable in templates; store the formatted text on the event.', location);
}

function* handlers(blocks: readonly ProjectionBlockSyntax[]): Iterable<{ mappings: readonly MappingSyntax[]; events: readonly string[] }> {
    for (const block of blocks) {
        switch (block.kind) {
            case 'FromSyntax':
                yield { mappings: block.mappings, events: block.events.map(spec => spec.event) };
                break;
            case 'JoinSyntax':
                for (const entry of block.events) yield { mappings: entry.mappings, events: [entry.event] };
                break;
            case 'ChildrenSyntax':
            case 'NestedSyntax':
            case 'ProjectionVariantSyntax':
                yield* handlers(block.blocks);
                break;
        }
    }
}

function propertyHoles(mappings: readonly MappingSyntax[]): PathExpressionSyntax[] {
    return mappings.flatMap(mapping => {
        if ((mapping.kind !== 'SetMappingSyntax' && mapping.kind !== 'SetOnceMappingSyntax') || mapping.source?.kind !== 'TemplateExpressionSyntax') return [];
        return mapping.source.parts.flatMap(part => part.kind === 'TemplateInterpolationSyntax' && part.expression.kind === 'PathExpressionSyntax' ? [part.expression] : []);
    });
}

export function validateProjectionTemplates(application: ApplicationSyntax, context: ParserContext): void {
    const dateTimeTypes = new Set(['DateTime', ...application.concepts.filter(concept => concept.type === 'DateTime').map(concept => concept.name)]);
    const resolver = new AuthoringProductionResolver(application);
    const shapes = projectionShapes(application, resolver.slices);
    for (const { slice } of resolver.slices) {
        for (const { mappings, events } of slice.projections.flatMap(projection => [...handlers(projection.blocks)])) {
            const holes = propertyHoles(mappings);
            if (holes.length === 0) continue;

            const sources = events.flatMap(name => {
                const declaration = resolver.resolve(name, slice).declaration;
                return declaration?.kind === AuthoringProductionKind.Event ? [declaration.node as EventSyntax] : [];
            });
            const dateTimeHoles = holes.filter(hole => sources.some(source =>
                dateTimeTypes.has(shapes.property(source.properties, hole.path).value?.type.name ?? '')));
            for (const hole of dateTimeHoles) reportDateTimeTemplateHole(context, hole.location);
        }
    }
}
