// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';
import { contestedAnalysisPaths, hoverContent, responseAnalysis, validateLines } from '@cratis/screenplay-language';
import { describe, expect, it } from 'vitest';
import { WorkspaceApplication } from '../WorkspaceApplication';

const samples = new URL('../../../../Samples/', import.meta.url).pathname;

function playFiles(directory: string): string[] {
    return readdirSync(directory).flatMap(entry => {
        const full = join(directory, entry);
        return statSync(full).isDirectory() ? playFiles(full) : full.endsWith('.play') ? [full] : [];
    });
}

type Located = { readonly name?: string; readonly model?: { readonly name: string }; readonly scope?: readonly string[]; readonly source?: { readonly name: string }; readonly stream?: { readonly name: string } | string; readonly location?: { readonly path?: string; readonly line: number; readonly column: number } };

// What the whole-application lists hold, compared as sets: they follow the document order, which
// differs for the current file, but their content must not.
const entries = (items: readonly Located[]) => items.map(item => JSON.stringify([item.name ?? item.model?.name ?? item.source?.name, typeof item.stream === 'string' ? item.stream : item.stream?.name, item.scope, item.location])).sort();
const keys = (map: ReadonlyMap<number, unknown>) => [...map.keys()].sort((left, right) => left - right);

// The per-file projection of an analysis that must not depend on how the application was analysed.
function digest(analysis: ReturnType<typeof responseAnalysis>): unknown {
    return {
        diagnostics: analysis.diagnostics.map(diagnostic => JSON.stringify(diagnostic)).sort(),
        commands: keys(analysis.commands),
        specifications: keys(analysis.specifications),
        operationProductionLines: [...analysis.operationProductionLines!].sort((left, right) => left - right),
        operationContexts: keys(analysis.operations.contexts),
        eventSourceContexts: keys(analysis.eventSources.contexts),
        continuationResponses: [...analysis.continuationResponses!].map(([line, fields]) => [line, JSON.stringify(fields)]).sort(),
        calendarReads: [...analysis.calendarContext!.reads].sort(([left], [right]) => left - right),
        calendarMembers: analysis.calendarContext!.members,
        routes: analysis.eventSources.routes.map(route => JSON.stringify(route.location)),
        operationDeclarations: entries(analysis.operations.declarations),
        eventSourceDeclarations: entries(analysis.eventSources.declarations),
        targets: entries(analysis.eventSources.targets),
        ambiguousCandidates: entries(analysis.eventSources.ambiguousCandidates),
        readModels: entries(analysis.readModels),
        identityDetails: analysis.identityDetails,
    };
}

const unregistered = (documents: readonly { path: string; source: string; placement?: readonly string[]; isPlacementResolved?: boolean }[]) => documents.map(document => ({ ...document }));

function load(files: ReadonlyMap<string, string>, reversed: boolean): WorkspaceApplication {
    const application = new WorkspaceApplication();
    for (const [path, text] of reversed ? [...files].reverse() : files) application.set(path, text);
    return application;
}

// Per-file analysis, forced by handing over document copies the registry does not know.
function perFile(application: WorkspaceApplication, path: string) {
    const context = application.symbolsExcept(path);
    return { ...context, authoringDocuments: unregistered(context.authoringDocuments ?? []) };
}

function compare(files: ReadonlyMap<string, string>, reversed: boolean): { files: number; shared: number; contestedPaths: string[]; differing: string[] } {
    const application = load(files, reversed);
    const differing: string[] = [];
    let shared = 0;
    const contestedPaths: string[] = [];
    for (const [path, text] of files) {
        const lines = text.split('\n');
        const context0 = application.symbolsExcept(path);
        responseAnalysis(lines, context0.authoringDocuments ?? [], context0.authoringPlacement, context0.authoringPath, context0.authoringPlacementResolved !== false);
        const contested = contestedAnalysisPaths(context0.authoringDocuments ?? []);
        if (contested !== undefined && !contested.has(path)) shared++;
        else if (contested !== undefined) contestedPaths.push(path);
        const shared_ = context0;
        const baseline = perFile(application, path);
        const analysis = (context: typeof shared_) => digest(responseAnalysis(lines, context.authoringDocuments ?? [], context.authoringPlacement, context.authoringPath, context.authoringPlacementResolved !== false));
        const issues = (context: typeof shared_) => validateLines(lines, { application: context, path, placement: application.placementOf(path) });
        const hovers = (context: typeof shared_) => lines.flatMap((line, index) => index % 9 === 0 ? [...line.matchAll(/[A-Za-z_][A-Za-z0-9_]*/g)].slice(0, 2).map(match => hoverContent(lines, index, match[0], match.index! + 1, match.index! + 1 + match[0].length, context)) : []);
        const parts = [['analysis', analysis], ['issues', issues], ['hovers', hovers]] as const;
        for (const [part, form] of parts) {
            const left = JSON.stringify(form(shared_));
            const right = JSON.stringify(form(baseline));
            if (left !== right) {
                let at = 0;
                while (left[at] === right[at]) at++;
                differing.push(`${path} ${part} @${at}: ${left.slice(Math.max(0, at - 80), at + 120)} !== ${right.slice(Math.max(0, at - 80), at + 120)}`);
            }
        }
    }
    return { files: files.size, shared, contestedPaths, differing };
}

const apps = readdirSync(samples).filter(name => statSync(join(samples, name)).isDirectory());
const read = (name: string) => new Map(playFiles(join(samples, name)).map(file => [`${name}/${relative(join(samples, name), file)}`.replace(/^[^/]+\//, ''), readFileSync(file, 'utf8')] as const));
const merged = new Map(apps.flatMap(name => [...read(name)].map(([path, text]) => [`${name}/${path}`, text] as const)));

describe('when sharing one analysis of an application between its files', () => {
    for (const name of apps) {
        for (const reversed of [false, true]) {
            it(`should match the per-file analysis for ${name}${reversed ? ' in reverse order' : ''}`, () => {
                const result = compare(read(name), reversed);
                console.log(`shared-analysis ${name}${reversed ? ' reversed' : ''}: ${result.shared}/${result.files} files projected from the shared analysis; contested: ${result.contestedPaths.join(', ')}`);
                result.differing.should.deep.equal([]);
            }, 600_000);
        }
    }

    it('should match the per-file analysis for every sample merged into one application', () => {
        const result = compare(merged, false);
        console.log(`shared-analysis merged: ${result.shared}/${result.files} files projected from the shared analysis; contested: ${result.contestedPaths.join(', ')}`);
        expect(result.differing).toEqual([]);
    }, 1_800_000);
});
