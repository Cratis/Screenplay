// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { PropertySyntax } from '../Syntax/Declarations';
import { PropertyMappingSyntax } from '../Syntax/Expressions';
import { SpecificationSyntax } from '../Syntax/Specifications';
import { FeatureSyntax, SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { ProjectionShapes } from './ProjectionShapes';
import { RefusalDeclarations } from './RefusalDeclarations';
import { SpecificationAssignmentValidator } from './SpecificationAssignmentValidator';

const commands = (slice: SliceSyntax) => slice.commands;

export function validateScenarioReferences(declarations: RefusalDeclarations, shapes: ProjectionShapes, context: ParserContext, incomplete: boolean): void {
    const assignments = new SpecificationAssignmentValidator(declarations, shapes, context);
    const reference = (name: string, kind: string, values: readonly PropertyMappingSyntax[], location: SourceLocation, properties: readonly PropertySyntax[] | null): void => {
        if (properties === null) {
            if (!incomplete) context.error(DiagnosticCodes.InvalidSemanticBinding, `Specification ${kind} '${name}' is unresolved.`, location);
            return;
        }
        for (const value of values) {
            if (shapes.property(properties, value.property).missing) context.error(DiagnosticCodes.InvalidSemanticBinding, `The ${kind} property '${value.property}' is unresolved.`, value.location);
        }
        assignments.validate(values, properties);
    };
    const validateBody = (body: SpecificationSyntax, scope: readonly string[]) => {
        if (body.when !== null) {
            const { commandType, values, location } = body.when;
            reference(commandType, 'command', values, location, declarations.resolveInScope(commandType, scope, commands)?.node.properties ?? null);
        }
        const events = [...body.given, ...(body.whenAppended === null ? [] : [body.whenAppended]), ...body.thenEvents];
        for (const { eventType, values, location } of events) {
            reference(eventType, 'event', values, location, declarations.eventInScope(eventType, scope)?.properties ?? null);
        }
        for (const { name, properties, location } of [...body.givenReadModels, ...body.thenReadModels]) {
            reference(name, 'read model', properties, location, shapes.viewProperties(name, scope));
        }
        for (const { name, location } of body.thenAbsentReadModels ?? []) {
            reference(name, 'read model', [], location, shapes.viewProperties(name, scope));
        }
    };
    const visit = (features: readonly FeatureSyntax[], parent: readonly string[]): void => {
        for (const feature of features) {
            const scope = [...parent, feature.name];
            for (const scenario of feature.scenarios ?? []) {
                validateBody(scenario.given, scope);
                for (const step of scenario.steps) validateBody(step.body, scope);
            }
            visit(feature.features, scope);
        }
    };
    for (const module of declarations.application.modules) visit(module.features, [module.name]);
}
