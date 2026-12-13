// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { RepairChoice } from './RepairChoice';

export interface RenameChoice extends RepairChoice {
    name: string;
    kind: string;
}
