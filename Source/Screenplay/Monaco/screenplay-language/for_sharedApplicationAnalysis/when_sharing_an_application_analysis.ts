// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, expect, it } from 'vitest';
import type { AuthoringDocument } from '../AuthoringDocument';
import { responseAnalysis } from '../response-analysis';
import { contestedAnalysisPaths, shareAuthoringApplication } from '../shared-application-analysis';

const slice = (name: string, event: string) => ({ path: `${name}.play`, placement: [`Module${name}`, 'Orders'], source: `slice StateChange ${name}\n  command ${name}\n    id Uuid identifier\n    returns id\n    produces ${event}\n  event ${event}\n    note String` });
const application = (prefix: string): AuthoringDocument[] => ['A', 'B', 'C'].map(name => slice(`${prefix}${name}`, `${prefix}${name}Done`));

// What a caller gets for a file: the registered documents minus the file, as symbolsExcept hands them over.
const analyse = (documents: readonly AuthoringDocument[], path: string, source?: string) => {
    const current = documents.find(document => document.path === path)!;
    return responseAnalysis((source ?? current.source).split('\n'), documents.filter(document => document !== current), current.placement, path, true);
};
const comparable = (documents: readonly AuthoringDocument[], path: string, source?: string) => {
    const analysis = analyse(documents, path, source);
    return { commands: [...analysis.commands.keys()], diagnostics: analysis.diagnostics, operationProductionLines: [...analysis.operationProductionLines!] };
};

describe('when sharing an application analysis', () => {
    it('should serve every file of a registered application from one analysis', () => {
        const documents = application('One');
        shareAuthoringApplication(documents);
        const first = analyse(documents, 'OneA.play');

        expect(analyse(documents, 'OneA.play')).toBe(first);
        expect(contestedAnalysisPaths(documents)!.size).toBe(0);
        expect(comparable(documents, 'OneB.play')).toEqual(comparable(application('One'), 'OneB.play'));
    });

    it('should analyse a buffer that differs from the registered text on its own', () => {
        const documents = application('Two');
        shareAuthoringApplication(documents);
        const edited = `${documents[0].source}\n    comment String`;

        expect(comparable(documents, 'TwoA.play', edited)).toEqual(comparable(application('Two'), 'TwoA.play', edited));
        expect(analyse(documents, 'TwoA.play', edited)).not.toBe(analyse(documents, 'TwoA.play'));
    });

    it('should leave files that declare the same event to the per-file analysis', () => {
        const documents = [slice('ThreeA', 'Shared'), slice('ThreeB', 'Shared'), slice('ThreeC', 'Other')];
        shareAuthoringApplication(documents);
        analyse(documents, 'ThreeC.play');

        expect([...contestedAnalysisPaths(documents)!].sort()).toEqual(['ThreeA.play', 'ThreeB.play']);
    });

    it('should rebuild an entry evicted by more registered applications than the limit', () => {
        const registered = ['P', 'Q', 'R', 'S', 'T', 'U'].map(prefix => application(prefix));
        registered.forEach(documents => { shareAuthoringApplication(documents); analyse(documents, `${documents[0].path}`); });

        expect(contestedAnalysisPaths(registered[0])).toBeUndefined();
        expect(comparable(registered[0], 'PB.play')).toEqual(comparable(application('P'), 'PB.play'));
        expect(contestedAnalysisPaths(registered[0])!.size).toBe(0);
    });

    it('should not share an application whose registered text was changed afterwards', () => {
        const documents = application('Four');
        shareAuthoringApplication(documents);
        const changed = documents.map(document => document.path === 'FourB.play' ? { ...document, source: `${document.source}\n    comment String` } : document);

        expect(analyse(changed, 'FourA.play')).toBe(analyse(changed, 'FourA.play'));
        expect(contestedAnalysisPaths(changed)).toBeUndefined();
    });
});
