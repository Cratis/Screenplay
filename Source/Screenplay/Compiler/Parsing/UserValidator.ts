// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';

export function validateUsers(application: ApplicationSyntax, context: ParserContext): void {
    const personas = new Set(application.personas.map(persona => persona.name));
    const seen = new Set<string>();
    for (const user of application.users ?? []) {
        if (seen.has(user.name)) context.error(DiagnosticCodes.DuplicateUser, `User '${user.name}' is declared more than once`, user.location);
        seen.add(user.name);
        const unknown = new Set(user.personas.filter(name => !personas.has(name)));
        for (const name of unknown) context.error(DiagnosticCodes.UnknownUserPersona,
            `Unknown persona '${name}' for user '${user.name}' - declare it with 'persona ${name}'`, user.location);
    }
}
