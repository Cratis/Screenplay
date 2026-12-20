// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { JsonSchema } from './index';

export interface ProjectionValidationScope {
    indent: number;
    schema: JsonSchema | undefined;
    events: Map<string, { lineNumber: number; col: number }>;
}
