// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment happy-dom

import { act, createElement } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { useHost, visualizeTool, watchIntervalMilliseconds, type Host } from '../useHost';
import type { VisualizedModel } from '../VisualizedModel';

const app = vi.hoisted(() => ({
    connect: vi.fn(async () => undefined),
    getHostContext: () => undefined,
    getHostCapabilities: () => ({ serverTools: {} }),
    callServerTool: vi.fn(),
    ontoolresult: (_result: { structuredContent: unknown }) => undefined,
}));
vi.mock('@modelcontextprotocol/ext-apps/app-with-deps', () => ({ App: class { constructor() { return app; } } }));

const disk = { application: 'Shop', documents: [{ path: 'shop.play', source: 'module Sales' }] };
const draft = { ...disk, changes: [{ path: 'shop.play', source: 'module Storefront' }] };
const edited = { ...disk, documents: [{ path: 'shop.play', source: 'module Orders' }] };
const result = (structuredContent: unknown) => ({ structuredContent });

let root: Root;
let host: Host;

async function show(model: VisualizedModel) {
    await act(async () => app.ontoolresult(result(model)));
}

async function poll() {
    await act(async () => { await vi.advanceTimersByTimeAsync(watchIntervalMilliseconds); });
}

beforeEach(async () => {
    vi.useFakeTimers();
    vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
    app.callServerTool.mockReset();
    root = createRoot(document.createElement('div'));
    const Probe = () => { host = useHost(); return null; };
    await act(async () => root.render(createElement(Probe)));
});

afterEach(async () => {
    await act(async () => root.unmount());
    vi.useRealTimers();
    vi.unstubAllGlobals();
});

describe('when watching the board', () => {
    it('should keep the proposal during failed and unchanged polls and clear the stale notice on success', async () => {
        const drawn = { ...draft, revision: 'first' };
        await show(drawn);
        app.callServerTool
            .mockRejectedValueOnce(new Error('Disconnected'))
            .mockResolvedValueOnce({ isError: true, content: [{ type: 'text', text: 'Unavailable' }] })
            .mockRejectedValueOnce(new Error('Disconnected'))
            .mockResolvedValueOnce(result({ unchanged: true, revision: 'first' }))
            .mockResolvedValueOnce(result({ ...edited, revision: 'second' }));

        await poll();
        await poll();
        expect(host.stale).toBeUndefined();
        await poll();
        expect(host.stale).toBeInstanceOf(Error);
        expect(host.model).toBe(drawn);
        await poll();
        expect(host.stale).toBeUndefined();
        expect(host.model).toBe(drawn);
        expect(app.callServerTool).toHaveBeenLastCalledWith({ name: visualizeTool, arguments: { knownRevision: 'first' } });
        await poll();
        expect(host.model).toEqual({ ...edited, revision: 'second' });
    });

    it('should keep watching without revisions when the server only returns full models', async () => {
        await show(draft);
        app.callServerTool.mockResolvedValueOnce(result(disk)).mockResolvedValueOnce(result(edited));

        await poll();
        expect(host.model).toBe(draft);
        expect(app.callServerTool).toHaveBeenLastCalledWith({ name: visualizeTool, arguments: {} });
        await poll();
        expect(host.model).toBe(edited);
    });
});
