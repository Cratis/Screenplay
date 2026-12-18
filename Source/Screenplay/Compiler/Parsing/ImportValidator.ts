// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { dependencySourcesOf } from '../Syntax/DependencySources';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { builtViews } from './ReadModelDeclarationValidator';

export function validateImports(application: ApplicationSyntax, slices: AuthoringProductionResolver['slices'], context: ParserContext): void {
    if (application.imports.length === 0) return;
    const declared = new Set([...application.concepts, ...application.types].map(node => node.name));
    for (const { slice } of slices) {
        for (const node of [...eventDeclarations(slice), ...slice.commands, ...slice.readModels]) declared.add(node.name);
        for (const reducer of dependencySourcesOf(slice).reducers ?? []) declared.add(reducer.readModel);
        for (const name of slice.projections.flatMap(builtViews)) declared.add(name);
    }
    for (const { qualifiedName, location } of application.imports) {
        const name = qualifiedName.split('.').at(-1)!;
        if (declared.has(name)) context.warning(DiagnosticCodes.RedundantImport,
            `Import '${qualifiedName}' names '${name}', which this application declares - the import has no effect`, location);
    }
}
