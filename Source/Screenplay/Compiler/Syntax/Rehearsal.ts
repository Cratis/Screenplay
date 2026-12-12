// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SyntaxNode } from './SyntaxNode';

// 'rehearsal <Name>' - a stage inside the production deployment a caller selects per request, with the audiences it grants
// and the parts it suspends. The description is written only when present.
export interface RehearsalSyntax extends SyntaxNode {
    readonly kind: 'RehearsalSyntax';
    readonly name: string;
    readonly grants: readonly RehearsalGrantSyntax[];
    readonly suspends: readonly RehearsalSuspensionSyntax[];
    readonly description?: string | null;
}

// 'grants <Audience>' - every caller in the rehearsal holds the audience.
export interface RehearsalGrantSyntax extends SyntaxNode {
    readonly kind: 'RehearsalGrantSyntax';
    readonly audience: string;
}

// 'suspends <Module>[/<Feature>...][/<Slice>]' - the part is not there in the rehearsal.
export interface RehearsalSuspensionSyntax extends SyntaxNode {
    readonly kind: 'RehearsalSuspensionSyntax';
    readonly path: string;
}
