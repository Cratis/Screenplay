// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import type { EventModelDocument } from '@cratis/screenplay-event-models';
import { boardChanges } from '../boardChanges';
import { compileBoards } from '../compileBoards';

const source = (prose: Partial<Record<'module' | 'slice' | 'command' | 'event' | 'query' | 'specification' | 'operation' | 'application', string>>) => [
    ...prose.application === undefined ? [] : [`description "${prose.application}"`],
    'system Accounting',
    'module Projects',
    ...prose.module === undefined ? [] : [`  description "${prose.module}"`],
    '  feature Registration',
    '    slice StateChange Register',
    ...prose.slice === undefined ? [] : ['      documentation', '        ```markdown', `        ${prose.slice}`, '        ```'],
    '      operation NotifyAccounting',
    ...prose.operation === undefined ? [] : [`        description "${prose.operation}"`],
    '        uses Accounting',
    '      command Register',
    ...prose.command === undefined ? [] : [`        description "${prose.command}"`],
    '        name String',
    '        produces Registered',
    '          name = name',
    '        produces NotifyAccounting',
    '      event Registered',
    ...prose.event === undefined ? [] : [`        description "${prose.event}"`],
    '        name String',
    '      specification Registering',
    ...prose.specification === undefined ? [] : [`        description "${prose.specification}"`],
    '        when Register',
    '          name = "Ada"',
    '        then Registered',
    '          name = "Ada"',
    '    slice StateView Projects',
    '      readmodel Projects',
    '        name String',
    '      query ProjectByName => Projects?',
    ...prose.query === undefined ? [] : [`        description "${prose.query}"`],
    '        by name String',
    '',
].join('\n');

const compare = (current: Parameters<typeof source>[0], proposed: Parameters<typeof source>[0]) => {
    const boards = compileBoards({
        application: 'Projects',
        documents: [{ path: 'projects.play', source: source(current) }],
        changes: [{ path: 'projects.play', source: source(proposed) }],
    });
    const document: EventModelDocument = boards.proposed!.document;
    const feature = document.collections[0].modules[0].features[0];
    return { sets: boardChanges(boards.current.document, document), module: document.collections[0].modules[0], slice: feature.slices[0], view: feature.slices[1] };
};

describe('when the proposal only edits prose', () => {
    it.each([
        ['a command description', { command: 'Register a project' }, { command: 'Register a new project' }, 'command'],
        ['an event description', { event: 'A project was registered' }, { event: 'A project was added' }, 'event'],
        ['a slice documentation', { slice: 'Registers once' }, { slice: 'Registers twice' }, 'slice'],
        ['a module description', { module: 'Owns projects' }, { module: 'Owns every project' }, 'module'],
        ['a query description', { query: 'By name' }, { query: 'By exact name' }, 'view'],
        ['a specification description', { specification: 'Registers' }, { specification: 'Registers a project' }, 'slice'],
    ] as const)('should mark only the element that carries %s as changed', (_, current, proposed, marked) => {
        const { sets, module, slice, view } = compare(current, proposed);
        const element = { command: slice.command!.id, event: slice.events[0].id, slice: slice.id, module: module.id, view: view.id }[marked];
        expect([...sets.proposed.changes]).toEqual([[element, 'changed']]);
        expect([sets.proposed.added, sets.proposed.changed, sets.proposed.removed]).toEqual([0, 1, 0]);
    });

    it('should mark the slice and the command when only an operation description changes', () => {
        const { sets, slice } = compare({ operation: 'Open a cost center' }, { operation: 'Open a provisional cost center' });
        // The slice carries the operation, and the command's details quote it.
        expect([...sets.proposed.changes.keys()].sort()).toEqual([slice.id, slice.command!.id].sort());
        expect([sets.proposed.added, sets.proposed.changed, sets.proposed.removed]).toEqual([0, 2, 0]);
    });

    it('should mark nothing when only the application description changes', () => {
        // The application has no element on the board, so there is nothing to mark.
        const { sets } = compare({ application: 'First' }, { application: 'Second' });
        expect(sets.proposed.changes.size).toBe(0);
    });
});
