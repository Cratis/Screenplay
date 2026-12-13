// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { malformed, record, text } from './RepairContract';
import { RepairFailure } from './RepairFailure';
import type { RepairProvider } from './RepairProvider';

export function checkCancellation(signal?: AbortSignal): void {
    if (signal?.aborted) throw new RepairFailure('Cancelled', 'The repair request was cancelled.');
}

export async function call(provider: RepairProvider, tool: string, args: object, signal?: AbortSignal): Promise<unknown> {
    checkCancellation(signal);
    let abort: (() => void) | undefined;
    try {
        const result = await new Promise<unknown>((resolve, reject) => {
            abort = () => reject(new RepairFailure('Cancelled', 'The repair request was cancelled.'));
            signal?.addEventListener('abort', abort, { once: true });
            void provider.call(tool, args, signal).then(resolve, reject);
        });
        checkCancellation(signal);
        return result;
    } catch {
        checkCancellation(signal);
        throw new RepairFailure('ProviderFailure', 'Could not complete the request to the repair provider.');
    } finally {
        if (abort) signal?.removeEventListener('abort', abort);
    }
}

export async function callTool(provider: RepairProvider, tool: string, args: object, signal?: AbortSignal): Promise<Record<string, unknown>> {
    const envelope = record(await call(provider, tool, args, signal));
    const result = record(envelope.structuredContent);
    if (typeof envelope.isError !== 'boolean') malformed();
    if (envelope.isError) {
        const kind = text(result.failureKind);
        throw new RepairFailure(kind, 'The repair server refused the request.');
    }
    return result;
}
