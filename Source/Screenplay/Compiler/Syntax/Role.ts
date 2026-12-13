// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SyntaxNode } from './SyntaxNode';

// 'role <Name>' - a role the application owns, with what it means and the roles it carries. The description is written
// only when present, and operatorOnly only when the role says 'operator only'.
export interface RoleSyntax extends SyntaxNode {
    readonly kind: 'RoleSyntax';
    readonly name: string;
    readonly carries: readonly RoleCarriesSyntax[];
    readonly description?: string | null;
    readonly operatorOnly?: boolean;
}

// 'carries <Role>' - whoever holds the role holds the carried role too: a declared role, or a role another system owns,
// written 'prefix:name'.
export interface RoleCarriesSyntax extends SyntaxNode {
    readonly kind: 'RoleCarriesSyntax';
    readonly role: string;
}
