// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import { SpecificationSyntax } from '../Syntax/Specifications';
import { ParserContext } from './ParserContext';

export function validatePersonaCallers(application: ApplicationSyntax, context: ParserContext): void {
    const personas = application.personas.map(persona => persona.name);
    const validate = (specification: SpecificationSyntax) => {
        const reference = specification.givenCallerPersona;
        if (reference != null) {
            const count = personas.filter(name => name === reference.name).length;
            if (count !== 1) context.error(DiagnosticCodes.InvalidSpecificationCallerPersona, `${count === 0 ? 'Unknown' : 'Ambiguous'} persona '${reference.name}' - declared personas: ${personas.join(', ')}.`, reference.location);
        }
    };
    const visit = (features: readonly FeatureSyntax[]): void => {
        for (const feature of features) {
            visit(feature.features);
            for (const scenario of feature.scenarios ?? []) {
                validate(scenario.given);
                scenario.steps.forEach(step => validate(step.body));
            }
            for (const slice of feature.slices) slice.specifications.forEach(validate);
        }
    };
    for (const module of application.modules) visit(module.features);
}
