// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { RepairChoice } from './RepairChoice';
import type { RepairLocation } from './RepairLocation';

export interface RepairOccurrenceReport {
    readonly target: { name: string; kind: string; handle: RepairChoice['subject'] } | null;
    readonly rename: { available: boolean; reason: string | null };
    readonly candidates: readonly { name: string; kind: string }[];
    readonly occurrences: readonly (RepairLocation & { path: string; length: number; role: 'Declaration' | 'Reference' })[];
}
