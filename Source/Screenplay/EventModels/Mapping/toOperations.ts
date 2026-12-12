// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { operationDeclarations, SliceSyntax } from '@cratis/screenplay-compiler';
import { OperationItemDocument } from '../Document/EventModelDocument';
import { proseOf } from './proseOf';
import { SliceScope } from './SliceScope';

// The operations a slice declares, standalone first and then inline, as the board's operation items. The first
// declaration of a name wins so ids stay unique. Operations have no outcome type, so the signature has no outcome.
export function toOperations(slice: SliceSyntax, scope: SliceScope): OperationItemDocument[] {
    const seen = new Set<string>();
    const items: OperationItemDocument[] = [];
    for (const operation of operationDeclarations(slice)) {
        if (seen.has(operation.name)) continue;
        seen.add(operation.name);
        const inputs = operation.inputs.map(input => `${input.name}: ${input.type.name}${input.type.isCollection ? '[]' : ''}${input.type.isOptional ? ' optional' : ''}`);
        items.push({
            id: scope.idOf('operation', operation.name),
            system: operation.uses,
            name: operation.name,
            signature: `${operation.name}(${inputs.join(', ')})`,
            ...proseOf({ description: operation.description }),
        });
    }
    return items;
}
