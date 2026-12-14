// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { App } from '@modelcontextprotocol/ext-apps/app-with-deps';
import { applyHostTheme } from './applyHostTheme';
import { documentsSignature } from './documentsSignature';
import type { HostContainer } from './HostContainer';
import { toVisualizedModel } from './toVisualizedModel';
import type { VisualizedModel } from './VisualizedModel';

// The tool the board is the view of, and that it calls again to refresh.
export const visualizeTool = 'visualize-model';

// How often the board looks for changes to the model on disk while it is on screen.
export const watchIntervalMilliseconds = 2000;

export interface Host {
    readonly model?: VisualizedModel | Error;
    readonly stale?: Error;
    readonly container?: HostContainer;
    // Draws the board again from the server, with the arguments it was first drawn with. Left out when the
    // host does not let views call the server.
    readonly refresh?: () => void;
    // Switches between inline and fullscreen. Left out when the host offers no fullscreen.
    readonly toggleFullscreen?: () => void;
}

// The board's connection to the host that shows it: the model the visualize-model tool sent, where the
// board is shown, and what the host lets it ask for.
export function useHost(): Host {
    const app = useMemo(() => new App({ name: 'Screenplay event model board', version: '1.0.0' }, { availableDisplayModes: ['inline', 'fullscreen'] }), []);
    const [container, setContainer] = useState<HostContainer>();
    const [toolArguments, setToolArguments] = useState<Record<string, unknown>>({});
    const [connected, setConnected] = useState(false);
    const hostCapabilities = connected ? app.getHostCapabilities() : undefined;
    const { model, stale, draw, receive } = useBoardDrawing(app, hostCapabilities?.serverTools !== undefined);

    useEffect(() => {
        app.ontoolinput = params => {
            const argumentsForRefresh = { ...params.arguments };
            delete argumentsForRefresh.knownRevision;
            setToolArguments(argumentsForRefresh);
        };
        app.ontoolresult = receive;
        app.onhostcontextchanged = () => {
            applyHostTheme(app.getHostContext()?.theme);
            setContainer(app.getHostContext());
        };
        app.onteardown = async () => ({});
        app.connect()
            .then(() => {
                applyHostTheme(app.getHostContext()?.theme);
                setContainer(app.getHostContext());
                setConnected(true);
            })
            .catch(error => draw(asError(error)));
    }, [app, draw, receive]);

    const refresh = useCallback(() => {
        app.callServerTool({ name: visualizeTool, arguments: toolArguments })
            .then(receive)
            .catch(error => draw(asError(error)));
    }, [app, draw, receive, toolArguments]);

    const toggleFullscreen = useCallback(() => {
        const mode = container?.displayMode === 'fullscreen' ? 'inline' : 'fullscreen';
        app.requestDisplayMode({ mode }).then(result => setContainer(current => ({ ...current, displayMode: result.mode }))).catch(() => undefined);
    }, [app, container?.displayMode]);

    const displayModes = (app.getHostContext()?.availableDisplayModes ?? []) as readonly string[];
    return {
        model,
        stale,
        container,
        refresh: hostCapabilities?.serverTools ? refresh : undefined,
        toggleFullscreen: displayModes.includes('fullscreen') ? toggleFullscreen : undefined,
    };
}

function useBoardDrawing(app: App, canWatch: boolean) {
    const [model, setModel] = useState<VisualizedModel | Error>();
    const [stale, setStale] = useState<Error>();
    const drawn = useRef<VisualizedModel | undefined>(undefined);
    const failures = useRef(0);

    const recovered = useCallback(() => {
        failures.current = 0;
        setStale(undefined);
    }, []);

    const draw = useCallback((next: VisualizedModel | Error) => {
        drawn.current = next instanceof Error ? undefined : next;
        setModel(next);
    }, []);

    const receive = useCallback((result: Parameters<typeof toVisualizedModel>[0]) => {
        const next = toVisualizedModel(result);
        if (!(next instanceof Error)) {
            recovered();
        }
        if (next !== undefined) {
            draw(next);
        }
    }, [draw, recovered]);

    const acceptPoll = useCallback((result: Parameters<typeof toVisualizedModel>[0], previous: VisualizedModel | undefined) => {
        if (drawn.current !== previous) {
            return;
        }
        const current = toVisualizedModel(result);
        if (current instanceof Error) {
            throw current;
        }
        recovered();
        if (current === undefined) {
            return;
        }
        if (!sameBase(previous, current)) {
            draw(current);
        } else if (previous?.revision !== current.revision) {
            // Remember a newly supplied revision without replacing the visible proposal.
            drawn.current = previous && { ...previous, revision: current.revision };
        }
    }, [draw, recovered]);

    const failPoll = useCallback((error: unknown, previous: VisualizedModel | undefined) => {
        if (previous === undefined || drawn.current !== previous) {
            return;
        }
        if (++failures.current === 3) {
            setStale(asError(error));
        }
    }, []);

    useEffect(() => canWatch ? watchDisk(app, drawn, acceptPoll, failPoll) : undefined, [app, canWatch, acceptPoll, failPoll]);
    return { model, stale: model instanceof Error ? undefined : stale, draw, receive };
}

// The board follows disk even when a proposal is open. The proposal stays visible until its base changes.
function watchDisk(
    app: App,
    drawn: { readonly current: VisualizedModel | undefined },
    accept: (result: Parameters<typeof toVisualizedModel>[0], previous: VisualizedModel | undefined) => void,
    fail: (error: unknown, previous: VisualizedModel | undefined) => void
) {
    let looking = false;
    const look = () => {
        if (looking || document.visibilityState === 'hidden') {
            return;
        }

        looking = true;
        const previous = drawn.current;
        const knownRevision = previous?.revision;
        app.callServerTool({ name: visualizeTool, arguments: typeof knownRevision === 'string' ? { knownRevision } : {} })
            .then(result => accept(result, previous))
            .catch(error => fail(error, previous))
            .finally(() => { looking = false; });
    };
    const timer = window.setInterval(look, watchIntervalMilliseconds);
    return () => window.clearInterval(timer);
}

function sameBase(previous: VisualizedModel | undefined, current: VisualizedModel): boolean {
    if (previous === undefined) {
        return false;
    }
    if (previous.revision !== undefined && current.revision !== undefined) {
        return previous.revision === current.revision;
    }
    return documentsSignature(previous) === documentsSignature(current);
}

function asError(error: unknown): Error {
    return error instanceof Error ? error : new Error(String(error));
}
