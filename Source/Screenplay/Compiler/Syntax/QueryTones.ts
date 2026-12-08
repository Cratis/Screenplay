// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { ConditionSyntax } from './Conditions';
import type { SyntaxNode } from './SyntaxNode';

// The wire spells the values as the C# syntax enum does. Display and ESM use lowercase.
export type QueryTone = 'Success' | 'Warning' | 'Danger';

export interface QueryToneCaseSyntax extends SyntaxNode {
    readonly kind: 'QueryToneCaseSyntax';
    readonly tone: QueryTone;
    readonly label: string;
    readonly condition: ConditionSyntax | null;
}

export interface QueryToneSyntax extends SyntaxNode {
    readonly kind: 'QueryToneSyntax';
    readonly field: string;
    readonly cases: readonly QueryToneCaseSyntax[];
    readonly otherwise: QueryToneCaseSyntax | null;
}
