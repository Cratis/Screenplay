// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { ApplicationSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';

export function validateUsers(application: ApplicationSyntax, context: ParserContext): void {
    const users = application.users ?? [];
    if (users.length === 0) return;
    const personas = new Set(application.personas.map(persona => persona.name));
    const seen = new Set<string>();
    for (const { name, location, personas: userPersonas } of users) {
        if (seen.has(name)) context.error(DiagnosticCodes.DuplicateUser, `User '${name}' is declared more than once`, location);
        seen.add(name);
        for (const persona of new Set(userPersonas)) {
            if (!personas.has(persona)) context.error(DiagnosticCodes.UnknownUserPersona, `Unknown persona '${persona}' for user '${name}' - declare it with 'persona ${persona}'`, location);
        }
    }
}
