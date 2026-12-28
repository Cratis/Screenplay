// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { claimsTime, reservedPrimitiveTypeNames } from './PrimitiveNames';

// The parser admits every primitive name as a concept base; only the whole application knows whether it declares 'Time'.
export function validateConceptBases(application: ApplicationSyntax, context: ParserContext): void {
    if (!claimsTime(application)) return;
    for (const concept of application.concepts.filter(concept => concept.type === 'Time')) {
        context.error(DiagnosticCodes.UnknownPrimitiveType, `Unknown primitive type '${concept.type}' - this application declares 'Time' itself; expected ${reservedPrimitiveTypeNames.join(', ')} or Enum`, concept.location);
    }
}
