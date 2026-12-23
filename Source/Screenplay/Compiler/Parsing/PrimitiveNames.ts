// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ApplicationSyntax } from '../Syntax/Structure';

// The port of C# PrimitiveNames. `Time` became a primitive after applications could already declare it, so an
// application's own `Time` keeps the name.
export const primitiveTypeNames: readonly string[] = ['Uuid', 'String', 'Int', 'Decimal', 'Bool', 'Date', 'DateTime', 'Time'];

/** The names no declaration can take over. */
export const reservedPrimitiveTypeNames: readonly string[] = primitiveTypeNames.filter(name => name !== 'Time');

// A concept, type, enum or ordinary contract import named 'Time'. An import claims no shape, so it stays
// unresolved rather than becoming the primitive; a public event import names an event, not a type.
export function claimsTime(application: ApplicationSyntax): boolean {
    return application.concepts.some(concept => concept.name === 'Time') ||
        application.types.some(type => type.name === 'Time') ||
        application.imports.some(imported => imported.origin == null && imported.qualifiedName.split('.').at(-1) === 'Time');
}

export function primitiveTypeNamesIn(application: ApplicationSyntax): readonly string[] {
    return claimsTime(application) ? reservedPrimitiveTypeNames : primitiveTypeNames;
}
