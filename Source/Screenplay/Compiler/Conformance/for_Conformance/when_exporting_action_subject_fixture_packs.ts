// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { DiagnosticCodes } from '../../Diagnostics/DiagnosticCodes';
import { parse } from '../../ScreenplayCompiler';
import { resolveActionSubjects } from '../../ScreenActionSubjects';
import { ScreenActionSyntax, ScreenGuardedActionSyntax, ScreenSyntax } from '../../Syntax/Screens';
import { ScreenplaySyntaxWalker } from '../../Syntax/ScreenplaySyntaxWalker';
import { ApplicationSyntax } from '../../Syntax/Structure';
import { SyntaxNode } from '../../Syntax/SyntaxNode';
import { toSyntaxJson } from '../../Syntax/SyntaxJson';

const directory = fileURLToPath(new URL('../action-subjects/', import.meta.url));
const compiled = parse(readFileSync(`${directory}source.play`, 'utf8'));
const raw = toSyntaxJson(compiled.value);
const resolved = resolveActionSubjects(compiled.value);
const effective = resolved.value;
const relevant = new Set(['PLAY0319', 'PLAY0345', 'PLAY0346', 'PLAY0817', 'PLAY0818', 'PLAY0819', 'PLAY0820', 'PLAY0821']);

interface LocatedNode {
    path: string;
    kind: string;
    location: { line: number; column: number };
}

interface ScreenCase { name: string; focusPath: string; line: number }

function locations(value: unknown, path: string, cases?: ScreenCase[]): LocatedNode[] {
    if (Array.isArray(value)) return value.flatMap((child, index) => locations(child, `${path}[${index}]`, cases));
    if (value === null || typeof value !== 'object') return [];
    const node = value as Record<string, unknown>;
    const location = node.location as LocatedNode['location'] | undefined;
    const own = typeof node.kind === 'string' && location !== undefined ? [{ path, kind: node.kind, location: { line: location.line, column: location.column } }] : [];
    if (node.kind === 'ScreenSyntax') addScreenCase(node as unknown as ScreenSyntax, path, cases);
    return [...own, ...Object.entries(node).filter(([name]) => name !== 'location').flatMap(([name, child]) => locations(child, `${path}.${name}`, cases))];
}

function addScreenCase(screen: ScreenSyntax, path: string, cases?: ScreenCase[]): void {
    cases?.push({ name: screen.name, focusPath: path, line: screen.location.line });
}

interface SubjectScope { screen: string | null; slice: string | null; data: readonly string[] }

function subjects(value: unknown, path: string, inherited: SubjectScope): unknown[] {
    if (Array.isArray(value)) return value.flatMap((child, index) => subjects(child, `${path}[${index}]`, inherited));
    if (value === null || typeof value !== 'object') return [];
    const node = value as Record<string, unknown>;
    let scope = subjectScope(node, path, inherited);
    if (Array.isArray(node.directives)) {
        const local = node.directives.flatMap((child: { kind: string }, index) =>
            ['ScreenDataSyntax', 'ScreenNeedSyntax'].includes(child.kind) ? [`${path}.directives[${index}]`] : []);
        if (local.length > 0) scope = { ...scope, data: local };
    }
    const own = ['ScreenActionSyntax', 'ScreenGuardedActionSyntax', 'ToolbarItemSyntax'].includes(String(node.kind)) ? [{ path, ...scope }] : [];
    return [...own, ...Object.entries(node).flatMap(([name, child]) => subjects(child, `${path}.${name}`, scope))];
}

function subjectScope(node: Record<string, unknown>, path: string, inherited: SubjectScope): SubjectScope {
    switch (node.kind) {
        case 'SliceSyntax': return { ...inherited, slice: path };
        case 'ScreenSyntax': return { ...inherited, screen: path, data: [] };
        case 'ScreenContributionSyntax': return { ...inherited, data: [] };
        default: return inherited;
    }
}

const cases: ScreenCase[] = [];
const authoredLocations = locations(compiled.value, '$', cases);
const exports = {
    'raw.syntax': raw,
    'effective.syntax': toSyntaxJson(effective),
    manifest: {
        protocol: 'Cratis.ActionSubjects/1', authored: 'source.play', rawSyntaxJson: 'typescript.raw.syntax.json', effectiveSyntaxJson: 'typescript.effective.syntax.json', diagnostics: 'typescript.diagnostics.json', context: 'typescript.context.json',
        cases: cases.sort((left, right) => left.line - right.line).map(({ name, focusPath }) => ({ name, focusPath })),
    },
    diagnostics: compiled.diagnostics.filter(diagnostic => relevant.has(diagnostic.code)).map(diagnostic => ({ code: diagnostic.code, severity: diagnostic.severity, message: diagnostic.message, location: { line: diagnostic.location.line, column: diagnostic.location.column } })),
    context: { source: 'source.play', application: raw, subjects: subjects(raw, '$', { screen: null, slice: null, data: [] }), locations: authoredLocations.sort((left, right) => left.path < right.path ? -1 : left.path > right.path ? 1 : 0) },
};

const regenerate = process.env.SCREENPLAY_REGENERATE_ACTION_SUBJECT_FIXTURES === '1';
if (regenerate) {
    for (const [name, value] of Object.entries(exports)) writeFileSync(`${directory}typescript.${name}.json`, `${JSON.stringify(value, null, 2)}\n`);
}

type Action = ScreenActionSyntax | ScreenGuardedActionSyntax;

class ActionCollector<T extends Action> extends ScreenplaySyntaxWalker {
    readonly actions: T[] = [];

    constructor(private readonly screen: string, private readonly kind: T['kind']) { super(); }

    override visitScreen(node: ScreenSyntax): void { if (node.name === this.screen) super.visitScreen(node); }
    override visitNode(node: SyntaxNode): void { if (node.kind === this.kind) this.actions.push(node as T); }
}

function findAction<T extends Action>(name: string, kind: T['kind'], application: ApplicationSyntax): T {
    const walker = new ActionCollector<T>(name, kind);
    walker.visitApplication(application);
    expect(walker.actions).toHaveLength(1);
    return walker.actions[0];
}

function action(name: string, application: ApplicationSyntax = effective): ScreenActionSyntax {
    return findAction<ScreenActionSyntax>(name, 'ScreenActionSyntax', application);
}

describe('when exporting action subject fixture packs', () => {
    for (const [screen, binding] of [
        ['InferredItem', 'item.rowId'], ['SameName', 'item.itemId'], ['CaseMismatch', 'item.rowId'], ['QualifiedDeclarations', 'item.rowId'], ['SlotScope', 'item.rowId'], ['OutletScope', 'item.itemId'],
        ['ApplicationSubject', 'item.itemId'], ['ModuleSubject', 'item.rowId'], ['FeatureSubject', 'item.itemId'], ['NestedSubject', 'item.rowId'],
        ['NeedAlone', 'item.itemId'], ['AliasedNeed', 'item.itemId'], ['NestedNeed', 'item.itemId'],
    ]) {
        it(`should resolve nominal identity in ${screen}`, () => {
            expect(action(screen).subject).toBe('Item');
            expect(action(screen).inputs!.find(input => input.name === 'itemId')!.binding).toBe(binding);
        });
    }
    for (const screen of ['ForeignKey', 'OptionalIdentifier', 'GeneratedIdentifier', 'PrimitiveIdentifier', 'AmbiguousInferred', 'MissingKey', 'UnresolvedDeclaration']) {
        it(`should not invent identity in ${screen}`, () => {
            expect(action(screen).subject ?? 'Screen').toBe('Screen');
            expect(action(screen).inputs ?? []).toEqual([]);
        });
    }
    it('should report an ambiguous free screen input once at the authored action', () => {
        const authored = action('AmbiguousFreeSubject', compiled.value);
        expect(action('AmbiguousFreeSubject').inputs ?? []).toEqual([]);
        const existing = action('AmbiguousKeys', compiled.value);
        for (const diagnostics of [resolved.diagnostics, compiled.diagnostics]) {
            const reported = diagnostics.filter(diagnostic => diagnostic.code === DiagnosticCodes.AmbiguousActionInputBinding).map(diagnostic => diagnostic.location);
            expect(reported.sort((left, right) => left.line - right.line)).toEqual([existing.location, authored.location]);
        }
    });
    it('should report one unresolved subject when a need and query are equally near', () => {
        const ambiguous = action('NeedBesideQuery');
        expect(ambiguous.inputs ?? []).toEqual([]);
        for (const diagnostics of [resolved.diagnostics, compiled.diagnostics]) {
            expect(diagnostics.filter(diagnostic => diagnostic.location.line === ambiguous.location.line && diagnostic.code === DiagnosticCodes.UnresolvedActionSubject)).toHaveLength(1);
        }
    });
    for (const [screen, collection] of [['GuardedNeed', false], ['GuardedCollectionNeed', true]] as const) {
        it(`should apply guarded screen cardinality in ${screen}`, () => {
            const guarded = findAction<ScreenGuardedActionSyntax>(screen, 'ScreenGuardedActionSyntax', effective);
            expect(guarded.alternatives[0].arguments.map(input => input.binding)).toEqual(collection ? [] : ['item.itemId']);
            for (const diagnostics of [resolved.diagnostics, compiled.diagnostics]) {
                const codes = diagnostics.filter(diagnostic => diagnostic.location.line === guarded.location.line).map(diagnostic => diagnostic.code);
                expect(codes).not.toContain(DiagnosticCodes.UnresolvedActionSubject);
                expect(codes.includes(DiagnosticCodes.UnsupportedActionSubjectContext)).toBe(collection);
            }
        });
    }
    it('should preserve explicit bindings without assuming fields for an undeclared shape', () => {
        const unknown = action('NeedWithoutShape');
        expect(unknown.inputs?.map(({ name, binding }) => ({ name, binding }))).toEqual([{ name: 'name', binding: 'item.externalLabel' }]);
        const lines = [unknown.location.line, unknown.inputs![0].location.line];
        for (const diagnostics of [resolved.diagnostics, compiled.diagnostics]) {
            const codes = diagnostics.filter(diagnostic => lines.includes(diagnostic.location.line)).map(diagnostic => diagnostic.code);
            expect(codes.filter(code => relevant.has(code) || code === DiagnosticCodes.UnknownActionArgumentProperty)).toEqual([]);
        }
    });
    it('should let a screen read need fields its declared shape does not list', () => {
        const reading = action('NeedReadingUndeclaredFields');
        const guarded = findAction<ScreenGuardedActionSyntax>('NeedReadingUndeclaredFields', 'ScreenGuardedActionSyntax', effective);
        expect(reading.inputs?.find(input => input.name === 'itemId')?.binding).toBe('item.itemId');
        expect(reading.inputs?.find(input => input.name === 'name')?.binding).toBe('item.externalLabel');
        expect(guarded.alternatives[0].condition).toMatchObject({ left: 'item.externalState' });
        for (const diagnostics of [resolved.diagnostics, compiled.diagnostics]) {
            const codes = diagnostics.filter(diagnostic => diagnostic.location.line >= reading.location.line).map(diagnostic => diagnostic.code);
            expect(codes).not.toContain(DiagnosticCodes.UnknownActionSubjectField);
        }
    });
    it('should not fill inputs from the provision or report the adopted screens as design-only', () => {
        expect(action('NeedAlone').inputs?.map(input => input.name)).toEqual(['itemId']);
        expect(compiled.diagnostics.map(diagnostic => diagnostic.code)).not.toContain(DiagnosticCodes.UnknownScreen);
        const adopted = cases.filter(screen => ['NestedSubject', 'AmbiguousFreeSubject', 'NeedAlone'].includes(screen.name)).map(screen => screen.line);
        expect(compiled.diagnostics.filter(diagnostic => diagnostic.code === DiagnosticCodes.DesignOnlyScreen && adopted.includes(diagnostic.location.line))).toEqual([]);
    });
    it('should preserve authored syntax', () => expect(toSyntaxJson(compiled.value)).toEqual(raw));
    it('should retain authored source locations', () => {
        const resolved = new Map(locations(effective, '$').map(entry => [entry.path, entry.location]));
        for (const entry of locations(compiled.value, '$')) expect(resolved.get(entry.path)).toEqual(entry.location);
    });
    it('should be idempotent', () => expect(toSyntaxJson(resolveActionSubjects(effective).value)).toEqual(toSyntaxJson(effective)));
    for (const [name, value] of Object.entries(exports)) {
        it(`should retain the typescript ${name} fixture`, () => {
            expect(regenerate, 'Fixture pack regenerated; review and rerun without SCREENPLAY_REGENERATE_ACTION_SUBJECT_FIXTURES').toBe(false);
            expect(value).toEqual(JSON.parse(readFileSync(`${directory}typescript.${name}.json`, 'utf8')));
        });
    }
    it('should agree with native diagnostics', () => {
        const native = JSON.parse(readFileSync(`${directory}native.diagnostics.json`, 'utf8')) as typeof exports.diagnostics;
        const order = (value: typeof exports.diagnostics) => [...value].sort((left, right) => left.location.line - right.location.line || left.code.localeCompare(right.code));
        expect(order(exports.diagnostics)).toEqual(order(native));
    });
});
