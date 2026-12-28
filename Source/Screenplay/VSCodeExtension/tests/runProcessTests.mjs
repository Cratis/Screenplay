// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
// The authorization specs run here too: which executable a path reaches differs per platform, and only this gate runs on all three.
const result = spawnSync(process.execPath, ['../../../node_modules/vitest/vitest.mjs', 'run', 'for_RepairProcess', 'for_RepairEnvironment'], { stdio: 'inherit', env: { ...process.env, SCREENPLAY_REQUIRE_REPAIR_SERVER: '1' } });
if (result.error) throw result.error;
process.exit(result.status ?? 1);
