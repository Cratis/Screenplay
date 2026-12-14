// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { PropertySyntax } from '../Syntax/Declarations';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { ApplicationSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import { projectionShapes } from './ProjectionShapes';

// Composite routing is checked by the native compiler; both compilers refuse update-only composite keys.
export function validateReadModelKeys(application: ApplicationSyntax, context: ParserContext): void {
    const { slices } = new AuthoringProductionResolver(application);
    const models = slices.flatMap(({ slice }) => slice.readModels);
    const allowed = new Set(models.flatMap(model => model.properties));
    class KeyOwners extends ScreenplaySyntaxWalker {
        // A graph node's key is checked by the graph validator, not by the read-model rules.
        visitGraph(): void {
        }

        visitProperty(syntax: PropertySyntax): void {
            if (syntax.isKey && !allowed.has(syntax)) {
                context.error(DiagnosticCodes.InvalidReadModelKey, 'The key modifier is only valid on top-level read-model properties.', syntax.location);
            }
            super.visitProperty(syntax);
        }
    }
    new KeyOwners().visitApplication(application);
    validateUpdateOnlyProjectionKeys(application, slices, context);
    for (const model of models) {
        const keys = model.properties.filter(property => property.isKey);
        const names = new Set<string>();
        for (const property of keys) {
            if (names.has(property.name)) context.error(DiagnosticCodes.InvalidReadModelKey, `Read-model key part '${property.name}' must be declared exactly once.`, property.location);
            names.add(property.name);
        }
        for (const property of keys) {
            if (keys.length > 1 && application.types.filter(type => type.name === property.type.name).length === 1) {
                context.error(DiagnosticCodes.InvalidReadModelKey, 'A read-model key part must be required and noncollection, cannot combine modifiers, and a multipart key must have scalar parts.', property.location);
            }
        }
    }
}

function validateUpdateOnlyProjectionKeys(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices'], context: ParserContext): void {
    const { viewProperties } = projectionShapes(application, slices);
    for (const { slice, scope } of slices) {
        for (const projection of slice.projections) {
            const updates = projection.blocks.filter(block => block.kind === 'FromSyntax' && block.updateOnly);
            if (updates.length === 0) continue;
            const keyCount = viewProperties(projection.readModel ?? projection.name, scope)?.filter(property => property.isKey).length ?? 0;
            if (keyCount < 2) continue;
            for (const update of updates) {
                context.error(DiagnosticCodes.InvalidUpdateOnlyHandler, 'An update-only handler requires a single read-model identifier, not a composite identifier', update.location);
            }
        }
    }
}
