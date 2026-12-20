// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DeclarationHeader } from './declarations';

/** A declaration and the zero-based bounds of its source block. */
export interface DeclarationSymbol {
    readonly header: DeclarationHeader;
    readonly startColumn: number;
    endLine: number;
    readonly children: DeclarationSymbol[];
}
