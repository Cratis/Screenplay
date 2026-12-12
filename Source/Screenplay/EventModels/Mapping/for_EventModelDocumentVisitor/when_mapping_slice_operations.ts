// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import { parse } from '@cratis/screenplay-compiler';
import { toEventModelDocument } from '../EventModelDocumentVisitor';
import { ids_in, problems_the_board_finds_in } from './given/the_board_schema';

const slicesOf = (source: string, compiles = true) => {
    const application = parse(source);
    expect(application.success).toBe(compiles);
    const document = toEventModelDocument(application.value, 'Example');
    return { document, slices: document.collections[0].modules[0].features[0].slices };
};

const operation = (name: string, ...lines: string[]) => [`      operation ${name}`, ...lines.map(line => `        ${line}`), '        uses Accounting'];

describe('when mapping slice operations', () => {
    it('should map a declared operation with its signature and description', () => {
        const { slices } = slicesOf(['system Accounting', 'module M', '  feature F', '    slice StateChange S',
            ...operation('NotifyAccounting', 'description "Open a provisional cost center"', 'projectId String', 'codes String[] optional'),
            '      event Recorded', '      command C', '        projectId String', '        codes String[] optional', '        produces Recorded', '        produces NotifyAccounting', '          projectId = projectId', ''].join('\n'));
        expect(slices[0].operations).toEqual([{
            id: expect.any(String), system: 'Accounting', name: 'NotifyAccounting',
            signature: 'NotifyAccounting(projectId: String, codes: String[] optional)', description: 'Open a provisional cost center',
        }]);
    });

    it('should map an inline operation after the standalone ones and leave blank descriptions out', () => {
        const source = ['system Accounting', 'module M', '  feature F', '    slice StateChange S',
            ...operation('First', 'description "  "'),
            '      event Recorded',
            '      command C',
            '        produces Recorded',
            '        produces operation SendWelcomeEmail',
            '          uses Accounting',
            ''].join('\n');
        const { slices } = slicesOf(source);
        expect(slices[0].operations!.map(item => item.name)).toEqual(['First', 'SendWelcomeEmail']);
        expect(slices[0].operations![0]).not.toHaveProperty('description');
        expect(slices[0].operations![1].signature).toBe('SendWelcomeEmail()');
    });

    it('should map an operation of an automation slice and keep the document valid with unique ids', () => {
        const source = ['system Accounting', 'module M', '  feature F', '    slice Automation S',
            ...operation('Notify', 'description "Tell accounting"'),
            '      event Recorded',
            '      reaction R',
            '        when Recorded',
            '          invokes Notify',
            ''].join('\n');
        const { document, slices } = slicesOf(source);
        expect(slices[0].operations!.map(item => item.name)).toEqual(['Notify']);
        expect(problems_the_board_finds_in(document)).toEqual([]);
        const ids = ids_in(document);
        expect(new Set(ids).size).toBe(ids.length);
    });

    it('should map a name declared twice once', () => {
        // The compiler refuses the duplicate (PLAY0498); the mapper still keeps ids unique for a model being repaired.
        const source = ['system Accounting', 'module M', '  feature F', '    slice StateChange S',
            ...operation('Notify', 'description "First"'),
            ...operation('Notify', 'description "Second"'),
            '      event Recorded',
            '      command C',
            '        produces Recorded',
            ''].join('\n');
        const { document, slices } = slicesOf(source, false);
        expect(slices[0].operations!.map(item => item.description)).toEqual(['First']);
        const ids = ids_in(document);
        expect(new Set(ids).size).toBe(ids.length);
    });

    it('should leave the operations out of a slice that declares none', () => {
        const { slices } = slicesOf('module M\n  feature F\n    slice StateChange S\n      event Recorded\n      command C\n        produces Recorded\n');
        expect(slices[0]).not.toHaveProperty('operations');
    });

    it('should keep the operation intent in the command details', () => {
        const source = ['system Accounting', 'module M', '  feature F', '    slice StateChange S',
            ...operation('Notify', 'description "Tell accounting"'),
            '      event Recorded',
            '      command C',
            '        produces Recorded',
            '        produces Notify',
            ''].join('\n');
        const { slices } = slicesOf(source);
        expect(slices[0].command!.logicDescription).toContain('Tell accounting');
    });
});
