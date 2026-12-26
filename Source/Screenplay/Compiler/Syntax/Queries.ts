// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { CommandCalendarSyntax } from './Calendar';
import { AuthorizeSyntax } from './Authorization';
import { ConditionSyntax } from './Conditions';
import type { AvailableSyntax } from './Availability';
import { TypeRefSyntax } from './Declarations';
import { ExpressionSyntax } from './Expressions';
import type { QueryToneSyntax } from './QueryTones';
import { SyntaxNode } from './SyntaxNode';

export interface QueryParameterSyntax extends SyntaxNode {
    readonly kind: 'QueryParameterSyntax';
    readonly name: string;
    readonly source?: ExpressionSyntax | null;
    readonly matching?: ConditionSyntax;
    readonly type: TypeRefSyntax;
}

export interface QueryRowFilterSyntax extends SyntaxNode {
    readonly kind: 'QueryRowFilterSyntax';
    readonly condition: ConditionSyntax;
}

export interface QueryComputedFieldSyntax extends SyntaxNode {
    readonly kind: 'QueryComputedFieldSyntax';
    readonly field: string;
    readonly from: string;
    readonly to: string;
}

export interface QuerySyntax extends SyntaxNode {
    readonly kind: 'QuerySyntax';
    // The 'available' gates, written only when present.
    readonly available?: readonly AvailableSyntax[];
    readonly name: string;
    readonly returnType: TypeRefSyntax;
    readonly by: QueryParameterSyntax | null;
    readonly byParts?: readonly QueryParameterSyntax[];
    readonly filters: readonly QueryParameterSyntax[];
    readonly rowFilters?: readonly QueryRowFilterSyntax[];
    readonly calendar?: CommandCalendarSyntax | null;
    readonly description: string | null;
    readonly isObservable: boolean;
    readonly scope: string | null;
    readonly authorize: AuthorizeSyntax | null;
    readonly narrow?: NarrowSyntax;
    readonly tones?: readonly QueryToneSyntax[];
    readonly computedFields?: readonly QueryComputedFieldSyntax[];
}

// 'narrow <Policy>' on a collection query: only the rows the policy allows are returned.
export interface NarrowSyntax extends SyntaxNode {
    readonly kind: 'NarrowSyntax';
    readonly policy: string;
}
