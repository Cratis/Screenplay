// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import { ApplicationSyntax, SliceSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';

const shortName = (qualifiedName: string): string => qualifiedName.slice(qualifiedName.lastIndexOf('.') + 1);

export function importNames(application: ApplicationSyntax): readonly string[] {
    return application.imports.map(imported => shortName(imported.qualifiedName));
}

export function viewNames(slice: SliceSyntax): readonly string[] {
    return [...slice.readModels.map(model => model.name), ...(dependencySourcesOf(slice).reducers ?? []).map(reducer => reducer.readModel),
        ...slice.projections.flatMap(projection => {
            const variants = projection.blocks.filter(block => block.kind === 'ProjectionVariantSyntax');
            return variants.length === 0 ? [projection.readModel ?? projection.name] : variants.map(variant => variant.name);
        })];
}

export function validateRedundantImports(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices'], context: ParserContext): void {
    if (application.imports.length === 0) return;
    const names = new Set([...application.concepts.map(concept => concept.name), ...application.types.map(type => type.name)]);
    for (const { slice } of slices) {
        for (const declaration of [...eventDeclarations(slice), ...slice.commands]) names.add(declaration.name);
        for (const view of viewNames(slice)) names.add(view);
    }
    for (const { qualifiedName, location } of application.imports) {
        const name = shortName(qualifiedName);
        if (names.has(name)) context.warning(DiagnosticCodes.RedundantImport, `Import '${qualifiedName}' names '${name}', which this application declares - the import has no effect`, location);
    }
}
