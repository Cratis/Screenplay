// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { ExpressionSyntax } from './Expressions';
import { ValidateSyntax } from './Commands';
import { SyntaxNode } from './SyntaxNode';
import { EventVisibility } from './EventVisibility';
import { GenerationSyntax } from './GenerationSyntax';

export interface TypeRefSyntax extends SyntaxNode {
    readonly kind: 'TypeRefSyntax';
    readonly name: string;
    readonly isCollection: boolean;
    readonly isOptional: boolean;
}

export interface PropertySyntax extends SyntaxNode {
    readonly kind: 'PropertySyntax';
    readonly name: string;
    readonly type: TypeRefSyntax;
    readonly isIdentifier: boolean;
    readonly isGenerated?: boolean;
    readonly isSubject?: boolean;
    readonly isKey?: boolean;
    // Parser-owned escape evidence, excluded from structural JSON.
    readonly nameWasEscaped?: boolean;
}

export interface DomainSyntax extends SyntaxNode {
    readonly kind: 'DomainSyntax';
    readonly name: string;
}

export interface ImportSyntax extends SyntaxNode {
    readonly kind: 'ImportSyntax';
    readonly qualifiedName: string;
    readonly visibility?: EventVisibility;
    readonly origin?: string | null;
}

export interface ConceptAttributeSyntax extends SyntaxNode {
    readonly kind: 'ConceptAttributeSyntax';
    readonly name: string;
    readonly reason: string | null;
    readonly scope?: string | null;
    readonly specialCategory?: string | null;
    readonly criminal?: boolean;
}

export interface ConceptSyntax extends SyntaxNode {
    readonly description?: string | null;
    readonly kind: 'ConceptSyntax';
    readonly name: string;
    readonly validations?: readonly ValidateSyntax[];
    readonly type: string;
    readonly attributes: readonly ConceptAttributeSyntax[];
    readonly values: readonly string[];
    /** Explicit int32 numbers parallel to values; absent for positional members. */
    readonly valueNumbers?: readonly number[] | null;
    readonly generation?: GenerationSyntax | null;
}

export interface TypeSyntax extends SyntaxNode {
    readonly kind: 'TypeSyntax';
    readonly name: string;
    readonly properties: readonly PropertySyntax[];
    readonly description: string | null;
}

// 'tag <value>' on an event - an identifier, a string or a context expression.
export interface TagSyntax extends SyntaxNode {
    readonly kind: 'TagSyntax';
    readonly value: ExpressionSyntax;
}

export interface EventSyntax extends SyntaxNode {
    readonly kind: 'EventSyntax';
    readonly visibility?: EventVisibility;
    readonly origin?: string | null;
    readonly name: string;
    readonly properties: readonly PropertySyntax[];
    readonly tags: readonly TagSyntax[];
    readonly generation: number;
    readonly hasGenerationMarker: boolean;
    readonly id: string | null;
    readonly description: string | null;
    readonly documentation: string | null;
}

export interface ReadModelSyntax extends SyntaxNode {
    readonly kind: 'ReadModelSyntax';
    readonly isPassive?: boolean;
    readonly stream?: import('./EventSources').CommandStreamSyntax;
    readonly streamCandidates?: readonly import('./EventSources').CommandStreamSyntax[];
    // 'sink <Name>' - the named sink the read model is stored in; absent means the default read-model sink.
    readonly sink?: string;
    readonly documentation?: string | null;
    readonly name: string;
    readonly properties: readonly PropertySyntax[];
    readonly description: string | null;
}
