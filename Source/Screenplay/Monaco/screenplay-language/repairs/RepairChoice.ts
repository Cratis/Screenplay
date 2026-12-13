// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

export interface RepairChoice {
    readonly code: string;
    readonly title: string;
    readonly location: { readonly path: string; readonly line: number; readonly column: number };
    readonly retiredSemanticAddresses?: readonly unknown[];
}
