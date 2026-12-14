// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { SyntaxNode } from './SyntaxNode';

/** A group the application owns. Its membership is decided at runtime. */
export interface GroupSyntax extends SyntaxNode {
    readonly kind: 'GroupSyntax';
    readonly name: string;
    readonly description?: string;
}
