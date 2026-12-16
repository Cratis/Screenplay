// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { documentPlacement, PlayPlacement } from '../Files/PlayPlacement';
import { parseForAuthoring } from '../ScreenplayCompiler';
import { InvalidSyntaxJson } from '../Syntax/InvalidSyntaxJson';
import { ApplicationSyntax } from '../Syntax/Structure';
import { toCompleteSyntaxJson } from '../Syntax/SyntaxJson';
import { FormatSourceResult } from './FormatSourceResult';
import { layoutSource } from './SourceLayout';
import { authoredLines, sameTokens } from './SourceLexemes';

/** Returns layout only when it preserves the original source. For an imported fragment, pass its resolved placement. */
export function formatSource(source: string, path?: string, placement: PlayPlacement = documentPlacement): FormatSourceResult {
    // An editor buffer typically has no BOM, but a string read from a file can, as in the CLI's snapshot.
    const bom = source.startsWith('\uFEFF') ? '\uFEFF' : '';
    const result = formatLayout(source.slice(bom.length), path, placement);
    return bom && result.success ? { success: true, text: bom + result.text } : result;
}

function formatLayout(source: string, path: string | undefined, placement: PlayPlacement): FormatSourceResult {
    // Like the CLI, check the document's syntax, not contracts that require the assembled application.
    const original = parseForAuthoring(source, path, placement, false);
    if (!original.success) {
        const diagnostic = original.diagnostics.find(item => item.severity === 'error')!;
        return { success: false, reason: `${diagnostic.location.line}:${diagnostic.location.column} ${diagnostic.code}: ${diagnostic.message}` };
    }

    const before = authoredLines(source);
    const text = layoutSource(source, before, original.value);
    const after = authoredLines(text);
    if (!sameTokens(before, after)) return { success: false, reason: 'Formatting changed the source tokens or comments.' };

    const reparsed = parseForAuthoring(text, path, placement, false);
    const refusal = syntaxRefusal(original.value, reparsed);
    if (refusal !== undefined) return { success: false, reason: refusal };
    if (layoutSource(text, after, reparsed.value) !== text) {
        return { success: false, reason: 'Formatting did not produce identical source a second time.' };
    }
    return { success: true, text };
}

function syntaxRefusal(original: ApplicationSyntax, reparsed: ReturnType<typeof parseForAuthoring>): string | undefined {
    try {
        if (reparsed.success && JSON.stringify(toCompleteSyntaxJson(original)) === JSON.stringify(toCompleteSyntaxJson(reparsed.value))) return undefined;
        return 'The formatted source does not parse to the original syntax.';
    } catch (error) {
        if (!(error instanceof InvalidSyntaxJson)) throw error;
        return error.message;
    }
}
