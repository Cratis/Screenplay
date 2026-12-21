// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import { PropertyMappingSyntax } from '../Syntax/Expressions';
import { ReactionTriggerSyntax } from '../Syntax/Reactions';
import { SliceSyntax } from '../Syntax/Structure';
import { declarationGroups } from './DeclarationGroups';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { RefusalDeclarations } from './RefusalDeclarations';

export function validateEventGenerations(slices: readonly { slice: SliceSyntax }[], context: ParserContext): void {
    for (const { slice } of slices) for (const events of declarationGroups(eventDeclarations(slice), event => event.name)) {
        const unmarked = events.filter(event => event.generation === 1 && !event.hasGenerationMarker).length;
        for (const group of declarationGroups(events, event => event.generation)) for (const event of group.slice(1)) {
            const duplicateUnmarked = event.generation === 1 && !event.hasGenerationMarker && unmarked > 1;
            context.error(DiagnosticCodes.DuplicateEventGeneration,
                duplicateUnmarked
                    ? `Event '${event.name}' is declared more than once without a generation marker in slice '${slice.name}' (both are generation 1)`
                    : `Event '${event.name}' declares generation ${event.generation} more than once in slice '${slice.name}'`,
                event.location);
        }
        let previous = 0;
        for (const event of [...events].sort((left, right) => left.generation - right.generation)) {
            if (event.generation > previous + 1) context.error(DiagnosticCodes.MissingEventGeneration, `Event '${event.name}' in slice '${slice.name}' is missing generation ${previous + 1} before generation ${event.generation}`, event.location);
            previous = event.generation;
        }
    }
}

function reactionProductions(trigger: ReactionTriggerSyntax) {
    return [
        ...trigger.produces,
        ...trigger.invokes.flatMap(invocation => (invocation.onRefused ?? []).flatMap(branch => branch.produces)),
        ...trigger.invokes.flatMap(invocation => (invocation.branches ?? []).flatMap(branch => branch.produces)),
    ];
}

export function validateEventFields(declarations: RefusalDeclarations, shapes: ProjectionShapes, productions: AuthoringProductionResolver, context: ParserContext): void {
    for (const { slice } of declarations.slices) {
        const validate = (event: string, assignments: readonly PropertyMappingSyntax[]): void => {
            if (assignments.length === 0) return;
            const properties = declarations.event(event, slice)?.properties ?? null;
            for (const assignment of assignments) if (shapes.property(properties, assignment.property).missing) {
                context.error(DiagnosticCodes.UnknownEventField, `Event '${event}' declares no field '${assignment.property}'${nameSuggestionSuffix(assignment.property, properties?.map(property => property.name) ?? [])}`, assignment.location);
            }
        };
        const producers = [...slice.commands.flatMap(command => command.produces), ...slice.reactions.flatMap(reaction => reaction.triggers.flatMap(reactionProductions))];
        for (const producer of producers) if (productions.isEventProduction(producer, slice)) validate(producer.event, producer.mappings);
        for (const capture of slice.captures) {
            const appends = [...capture.appends, ...capture.children.flatMap(children => children.appends), ...capture.nested.flatMap(nested => nested.appends)];
            for (const append of appends) validate(append.event, append.mappings ?? []);
        }
        for (const specification of slice.specifications) for (const step of [...specification.given, ...specification.thenEvents]) {
            validate(step.eventType, step.values);
        }
    }
}
