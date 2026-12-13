// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/** Host-owned access to one trusted MCP workspace session. See the package README for reply shapes. */
export interface RepairProvider {
    call(tool: string, args: object, signal?: AbortSignal): Promise<unknown>;
}
