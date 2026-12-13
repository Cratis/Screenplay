// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { AuthorizeSyntax } from './Authorization';
import { AvailableSyntax } from './Availability';
import { SyntaxNode } from './SyntaxNode';

// 'rehearsal <Name>' - a stage inside the production deployment a caller selects per request, with the audiences it grants
// and the parts it suspends. The description, the access gates and the overrides are written only when present.
export interface RehearsalSyntax extends SyntaxNode {
    readonly kind: 'RehearsalSyntax';
    readonly name: string;
    readonly grants: readonly RehearsalGrantSyntax[];
    readonly suspends: readonly RehearsalSuspensionSyntax[];
    readonly description?: string | null;
    readonly available?: readonly AvailableSyntax[];
    readonly authorize?: AuthorizeSyntax | null;
    readonly overrides?: RehearsalOverridesSyntax | null;
}

// 'overrides narrow | widen for <Audiences>' with an optional nested 'authorize <Policy>': who may override availability per
// request while in the rehearsal.
export interface RehearsalOverridesSyntax extends SyntaxNode {
    readonly kind: 'RehearsalOverridesSyntax';
    readonly permission: RehearsalOverridePermission;
    readonly available: AvailableSyntax;
    readonly authorize?: AuthorizeSyntax | null;
}

// Narrow may switch parts and audiences off only; widen may switch them on and off.
export type RehearsalOverridePermission = 'Narrow' | 'Widen';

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
