// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// @vitest-environment happy-dom

import { act, createElement } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { BoardApp } from '../BoardApp';
import { prepareBoardDom } from '../../Views/for_DependencyMapView/given/real_board_dom';
import { expectAuthoredProseVisible } from '../../Views/for_DependencyMapView/given/authored_prose';

vi.mock('../useHost', async () => {
    const { authoredProseSource } = await import('../../Views/for_DependencyMapView/given/authored_prose');
    return { useHost: () => ({
        model: { application: 'Work', documents: [{ path: 'work.play', source: authoredProseSource }] },
        refresh: vi.fn(), toggleFullscreen: vi.fn(),
    }) };
});

let host: HTMLDivElement;
let root: Root;

beforeEach(async () => {
    prepareBoardDom();
    host = document.createElement('div');
    document.body.appendChild(host);
    root = createRoot(host);
    await act(async () => root.render(createElement(BoardApp)));
});
afterEach(async () => {
    await act(async () => root.unmount());
    host.remove();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
});

describe('when showing authored prose in the real MCP board', () => {
    it('should show each description, or the documentation when there is no description', () => {
        expectAuthoredProseVisible(host.querySelector('.screenplay-board-view')!);
    });

    it('should show the documentation beside the description when the reader focuses it', async () => {
        const description = [...host.querySelectorAll<HTMLElement>('.event-model-description')].find(element => element.textContent?.trim() === 'Owns invoice decisions')!;
        await act(async () => description.focus());
        expect(document.body.textContent).toContain('Billing boundary notes');
    });
});
