// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../Files/PlayApplicationAssembly';
import { commentStart, splitLines } from '../Parsing/SourceLineSplitter';
import { parseForAuthoring } from '../ScreenplayCompiler';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { ToolbarItemSyntax } from '../Syntax/Screens';
import { SyntaxNode } from '../Syntax/SyntaxNode';
import { applyQuickFixEdits, QuickFix, QuickFixOptions } from './QuickFixes';

const code = DiagnosticCodes.ConflictingInputChoice;

export function preparePropertyChoiceQuickFixes(source: string, options: Pick<QuickFixOptions, 'placement' | 'path' | 'documents'>): (line?: number) => QuickFix[] {
    if (!/^\s*choose\s+\S+\s+from\s+query\b/mu.test(source)) return () => [];
    const path = options.path ?? 'current.play';
    const documents = options.documents;
    if (documents !== undefined && documents.get(path) !== source) return () => [];
    const analyze = (text: string) => documents === undefined
        ? parseForAuthoring(text, path, options.placement)
        : compileApplication(new Map(documents).set(path, text));
    const original = analyze(source);
    const conflicts = new Set(original.diagnostics.filter(diagnostic => diagnostic.code === code && diagnostic.location.path === path).map(diagnostic => diagnostic.location.line));
    if (conflicts.size === 0) return () => [];

    const lines = splitLines(source);
    const offers = new Map<number, () => QuickFix[]>();
    class ConflictingItems extends ScreenplaySyntaxWalker {
        override visitNode(node: SyntaxNode): void {
            if (node.kind !== 'ToolbarItemSyntax') return;
            const item = node as ToolbarItemSyntax;
            for (const choice of item.choices ?? []) {
                if (choice.location.path !== path || !conflicts.has(choice.location.line)) continue;
                const [binding, ...duplicates] = item.parameters.filter(parameter => parameter.name === choice.property);
                if (binding === undefined || duplicates.length !== 0) continue;
                offers.set(choice.location.line, () => [
                    removeLine(choice.location.line, choice.location.line, 'Remove the choice and keep the parameter binding'),
                    removeLine(choice.location.line, binding.location.line, 'Remove the parameter binding and keep the choice'),
                ].filter(fix => fix !== undefined));
            }
        }
    }
    new ConflictingItems().visitApplication(original.value);

    function removeLine(diagnosticLine: number, number: number, title: string): QuickFix | undefined {
        const line = lines[number - 1];
        if (line === undefined || commentStart(line.raw) >= 0) return undefined;
        const start = line.startOffset;
        const fix: QuickFix = { line: diagnosticLine, diagnosticCode: code, title, scope: 'occurrence',
            edits: [{ start, length: (lines[number]?.startOffset ?? source.length) - start, text: '' }] };
        const candidate = applyQuickFixEdits(source, fix.edits);
        return candidate !== undefined && analyze(candidate).success ? fix : undefined;
    }

    const verified = new Map<number, QuickFix[]>();
    function fixesAt(line: number): QuickFix[] {
        if (!verified.has(line)) verified.set(line, offers.get(line)?.() ?? []);
        return verified.get(line)!;
    }
    return line => line === undefined ? [...offers.keys()].flatMap(fixesAt) : fixesAt(line);
}
