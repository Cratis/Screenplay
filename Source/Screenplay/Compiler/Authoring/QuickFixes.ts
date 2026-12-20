// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Diagnostic } from '../Diagnostics/Diagnostic';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { compileApplication } from '../Files/PlayApplicationAssembly';
import { PropertyChoiceWalker } from '../Parsing/PropertyChoiceValidator';
import { PlayPlacement } from '../Files/PlayPlacement';
import { checkPortableMatchPattern } from '../Parsing/checkPortableMatchPattern';
import { ValidationRuleSyntax } from '../Syntax/Commands';
import { stringBodyPattern } from '../Text/StringLiteral';
import { complianceWireName } from '../Parsing/ConceptComplianceParser';
import { commentStart, splitLines } from '../Parsing/SourceLineSplitter';
import { implicitConjunctionTokens, isAuthorizeContinuation } from '../Parsing/AuthorizeParser';
import { parseForAuthoring } from '../ScreenplayCompiler';
import { EventSyntax } from '../Syntax/Declarations';
import { AuthoringProductionKind, AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { suggestName } from '../Diagnostics/NameSuggestions';
import { SliceSyntax } from '../Syntax/Structure';
import { TranslationDirection } from '../Syntax/TranslationDirection';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { pattern } from '../Text/patterns';
import { QuickFixCandidate } from './QuickFixCandidate';
import { prepareTimelineQuickFixes } from './TimelineQuickFixes';
import { prepareActionSubjectQuickFixes } from './ActionSubjectQuickFixes';
import { prepareAppearanceQuickFixes } from './AppearanceQuickFixes';
import { rewriteInlineJson } from './StructuredValueQuickFix';

export interface QuickFixEdit {
    /** Destination document for an application-snapshot repair; absent for a buffer-local edit. */
    readonly path?: string;
    readonly start: number;
    readonly length: number;
    readonly text: string;
}

export interface QuickFix {
    /** Original diagnostic line, which may differ from the edited import's line. */
    readonly line?: number;
    readonly diagnosticCode: string;
    readonly title: string;
    readonly scope: 'occurrence' | 'document';
    readonly edits: readonly QuickFixEdit[];
}

export interface QuickFixOptions {
    readonly path?: string;
    readonly documents?: ReadonlyMap<string, string>;
    readonly line?: number;
    readonly placement?: PlayPlacement;
    readonly diagnosticCode?: string;
}

const suggestedNameCodes = new Set<string>([DiagnosticCodes.UnknownPrimitiveType, DiagnosticCodes.UnknownType, DiagnosticCodes.InvalidSemanticBinding, DiagnosticCodes.UnknownEvent]);
const quickFixDiagnosticCodes: ReadonlySet<unknown> = new Set([
    ...suggestedNameCodes,
    DiagnosticCodes.InferredActionSubject,
    DiagnosticCodes.ChangedActionSubject,
    DiagnosticCodes.EventFromLaterSlice,
    DiagnosticCodes.DeprecatedStudioTextRulePattern,
    DiagnosticCodes.DuplicateComplianceMarker,
    DiagnosticCodes.LegacyOptionalSuffix,
    DiagnosticCodes.LegacyComplianceMarker,
    DiagnosticCodes.RedundantEventId,
    DiagnosticCodes.PublicTranslationRequiresDirection,
    DiagnosticCodes.LegacyProfileLayout,
    DiagnosticCodes.RedundantCompositeKeyBraces,
    DiagnosticCodes.ImplicitAuthorizationConjunction,
    DiagnosticCodes.InlineJsonValue,
    DiagnosticCodes.DeprecatedAppearanceMember,
    DiagnosticCodes.ConflictingInputChoice,
]);

export function isQuickFixDiagnostic(code: unknown): code is string {
    return quickFixDiagnosticCodes.has(code);
}

// Diagnostics point at the complete type, not at the suffix. Never derive edits from message text.
export function legacyOptionalTypeLength(line: string, diagnostic: Diagnostic): number {
    if (diagnostic.code !== DiagnosticCodes.LegacyOptionalSuffix) return 0;
    return /^[\p{L}\p{Mn}\p{Nd}\p{Pc}.]+(?:\[\])?\?/u.exec(line.slice(diagnostic.location.column - 1))?.[0].length ?? 0;
}

export function findQuickFixes(source: string, options: QuickFixOptions = {}): QuickFix[] {
    return prepareQuickFixes(source, options)(options.line, options.diagnosticCode);
}

// One immutable buffer version owns the analysis and document verdict. Cursor moves reuse them;
// single-occurrence verdicts have a bounded cache. Range requests verify the independent recipes
// together once per version, rather than reparsing N times for N intersecting markers.
export function prepareQuickFixes(source: string, options: Pick<QuickFixOptions, 'placement' | 'path' | 'documents'> = {}): (line?: number | readonly { line: number; diagnosticCode: string }[], diagnosticCode?: string) => QuickFix[] {
    const local = prepareLocalQuickFixes(source, options);
    let timeline: ReturnType<typeof prepareTimelineQuickFixes> | undefined;
    let subjects: ReturnType<typeof prepareActionSubjectQuickFixes> | undefined;
    let choices: ReturnType<typeof preparePropertyChoiceQuickFixes> | undefined;
    let appearance: ReturnType<typeof prepareAppearanceQuickFixes> | undefined;
    const appearanceFixes = (line?: number, code?: string) => (appearance ??= prepareAppearanceQuickFixes(source, options))(line, code);
    const subjectFixes = (line?: number, code?: string) => (subjects ??= prepareActionSubjectQuickFixes(source, options))(line, code);
    return (line, diagnosticCode) => {
        const requests = typeof line === 'number' ? [{ line, diagnosticCode }] : line ?? [];
        const localFixes = local(line, diagnosticCode);
        const selected = requests.filter(request => request.diagnosticCode === DiagnosticCodes.EventFromLaterSlice || (request.diagnosticCode === undefined && localFixes.length === 0));
        const fixes = selected.length === 0 ? [] : [...new Set(selected.map(request => request.line))].flatMap(line => (timeline ??= prepareTimelineQuickFixes(source, options))(line));
        const subjectRequests = requests.filter(request => request.diagnosticCode === undefined || request.diagnosticCode === DiagnosticCodes.InferredActionSubject || request.diagnosticCode === DiagnosticCodes.ChangedActionSubject);
        const actions = requests.length === 0 ? subjectFixes(undefined, diagnosticCode) : subjectRequests.flatMap(request => subjectFixes(request.line, request.diagnosticCode));
        // One repair covers the whole appearance block, so the markers of several deprecated lines select the same fix.
        const appearanceRequests = requests.filter(request => request.diagnosticCode === undefined || request.diagnosticCode === DiagnosticCodes.DeprecatedAppearanceMember);
        const appearanceAll = requests.length === 0 ? appearanceFixes(undefined, diagnosticCode) : appearanceRequests.flatMap(request => appearanceFixes(request.line, request.diagnosticCode));
        const appearanceActions = appearanceAll.filter((fix, index) => appearanceAll.findIndex(other => JSON.stringify(other.edits) === JSON.stringify(fix.edits)) === index);
        const choiceLines = requests.length === 0
            ? (isChoiceRequest(diagnosticCode) ? [undefined] : [])
            : new Set(requests.filter(request => isChoiceRequest(request.diagnosticCode)).map(request => request.line));
        const choiceActions = [...choiceLines].flatMap(line => (choices ??= preparePropertyChoiceQuickFixes(source, options))(line));
        return [...localFixes, ...fixes, ...actions, ...appearanceActions, ...choiceActions];
    };
}

function prepareLocalQuickFixes(source: string, options: Pick<QuickFixOptions, 'placement'>): (line?: number | readonly { line: number; diagnosticCode: string }[], diagnosticCode?: string) => QuickFix[] {
    const original = parseForAuthoring(source, undefined, options.placement);
    // PLAY0614 and the public-event boundary errors that follow from a missing direction are errors the repair itself removes,
    // so a document whose only errors are public-event boundary errors stays repairable.
    // Inline JSON (PLAY0833) is likewise an error its own repair removes.
    const publicEventCodes: ReadonlySet<string> = new Set([...Array.from({ length: 14 }, (_, index) => `PLAY0${607 + index}`), DiagnosticCodes.InlineJsonValue]);
    const acceptable = (parsed: ReturnType<typeof parseForAuthoring>): boolean => parsed.success || parsed.diagnostics.every(diagnostic => diagnostic.severity !== 'error' || publicEventCodes.has(diagnostic.code));
    const errorCodes = (parsed: ReturnType<typeof parseForAuthoring>): Set<string> => new Set(parsed.diagnostics.filter(diagnostic => diagnostic.severity === 'error').map(diagnostic => diagnostic.code));
    const baselineAcceptable = acceptable(original);
    if (!baselineAcceptable && !original.diagnostics.some(diagnostic => nameSuggestion(diagnostic) !== null)) return () => [];
    const lines = splitLines(source);
    const eventsByLine = new Map<number, EventSyntax>();
    const slicesByLine = new Map<number, SliceSyntax>();
    const rulesByLine = new Map<number, ValidationRuleSyntax>();
    // Index inline and standalone declarations once, without scanning the tree per diagnostic.
    const walker = new class extends ScreenplaySyntaxWalker {
        override visitValidationRule(rule: ValidationRuleSyntax): void { rulesByLine.set(rule.location.line, rule); super.visitValidationRule(rule); }
        override visitEvent(event: EventSyntax): void { eventsByLine.set(event.location.line, event); }
        override visitSlice(slice: SliceSyntax): void { slicesByLine.set(slice.location.line, slice); super.visitSlice(slice); }
    }();
    walker.visitApplication(original.value);
    const counts = new Map<string, number>();
    const byLine = new Map<number, QuickFixCandidate>();
    const nameFixes = new Map<number, QuickFix>();
    // Duplicate removal and legacy spelling can share a header. Keep their independently verified recipes separate.
    const duplicateByLine = new Map<number, QuickFix>();
    const duplicateVerdicts = new Map<number, QuickFix | undefined>();
    const events = new Map<number, EventSyntax>();
    let event: EventSyntax | undefined;
    for (const line of lines) {
        event = eventsByLine.get(line.number) ?? event;
        if (event !== undefined) events.set(line.number, event);
    }
    for (const diagnostic of original.diagnostics) {
        counts.set(diagnostic.code, (counts.get(diagnostic.code) ?? 0) + 1);
        const line = lines[diagnostic.location.line - 1];
        const nameFix = suggestedNameFix(diagnostic, line);
        if (nameFix !== undefined) nameFixes.set(line.number, nameFix);
        if (diagnostic.code === DiagnosticCodes.DuplicateComplianceMarker) {
            const edit = duplicateComplianceMarkerEdit(line.raw, line.startOffset);
            if (edit !== undefined) duplicateByLine.set(line.number, { diagnosticCode: diagnostic.code, title: 'Remove duplicate compliance markers', scope: 'occurrence', edits: [edit] });
        }
        const length = legacyOptionalTypeLength(line.raw, diagnostic);
        if (length > 0) {
            byLine.set(line.number, { line: line.number, fix: { diagnosticCode: diagnostic.code, title: "Use 'optional' instead of '?'", scope: 'occurrence', edits: [{ start: line.startOffset + diagnostic.location.column + length - 2, length: 1, text: ' optional' }] } });
        } else if (diagnostic.code === DiagnosticCodes.DeprecatedStudioTextRulePattern) {
            const rule = rulesByLine.get(line.number);
            if (rule?.rule !== 'Matches' || rule.value?.kind !== 'LiteralExpressionSyntax' || typeof rule.value.value !== 'string') continue;
            const replacement = checkPortableMatchPattern(rule.value.value).replacement;
            const match = new RegExp(`\\bmatches\\s+"${stringBodyPattern}"`).exec(line.raw);
            if (replacement === undefined || match === null) continue;
            const spellings = { Equal: '==', NotEqual: '!=', Contains: 'contains', NotContains: 'not contains', StartsWith: 'starts with', EndsWith: 'ends with' };
            const quoted = '"' + replacement.value.replace(/["\\\n\r\t]/g, character => JSON.stringify(character).slice(1, -1)) + '"';
            byLine.set(line.number, { line: line.number,
                fix: { diagnosticCode: diagnostic.code, title: 'Use the equivalent ordinal text rule', scope: 'occurrence', edits: [{ start: line.startOffset + match.index, length: match[0].length, text: spellings[replacement.kind] + ' ' + quoted }] },
                change: { node: rule, replacement: { ...rule, rule: replacement.kind, value: { ...rule.value, value: replacement.value } } as ValidationRuleSyntax } });
        } else if (diagnostic.code === DiagnosticCodes.LegacyComplianceMarker) {
            const edit = complianceMarkerEdit(line.raw, line.startOffset);
            if (edit !== undefined) byLine.set(line.number, { line: line.number, fix: { diagnosticCode: diagnostic.code, title: 'Use bare pii and secret compliance markers', scope: 'occurrence', edits: [edit] } });
        } else if (diagnostic.code === DiagnosticCodes.PublicTranslationRequiresDirection) {
            // PLAY0614 is only reported on the declaration line of a Translate slice that has no direction.
            const slice = slicesByLine.get(line.number)!;
            // Offer a direction only when exactly one is consistent with the slice: the other would add errors.
            const indent = /^\s*/.exec(line.raw)![0];
            const ending = source.includes('\r\n') ? '\r\n' : '\n';
            const candidates = [TranslationDirection.Inbound, TranslationDirection.Outbound].map(direction => ({ direction, text: `${ending}${indent}  direction ${direction === TranslationDirection.Inbound ? 'inbound' : 'outbound'}` }))
                .filter(candidate => {
                    // The insertion point is the end of an existing line, so the edit is always in bounds.
                    const edited = applyQuickFixEdits(source, [{ start: line.startOffset + line.raw.length, length: 0, text: candidate.text }])!;
                    const parsed = parseForAuthoring(edited, undefined, options.placement);
                    const originalCodes = errorCodes(original);
                    // Valid when the missing-direction error is gone and the direction introduces no kind of error the document lacked.
                    return acceptable(parsed) && ![...errorCodes(parsed)].some(code => code === DiagnosticCodes.PublicTranslationRequiresDirection || !originalCodes.has(code));
                });
            if (candidates.length === 1) {
                const [{ direction, text }] = candidates;
                byLine.set(line.number, { line: line.number, fix: { diagnosticCode: diagnostic.code, title: `Declare 'direction ${direction === TranslationDirection.Inbound ? 'inbound' : 'outbound'}'`, scope: 'occurrence', edits: [{ start: line.startOffset + line.raw.length, length: 0, text }] },
                    change: { node: slice, replacement: { ...slice, direction } as SliceSyntax } });
            }
        } else if (diagnostic.code === DiagnosticCodes.LegacyProfileLayout) {
            const fix = legacyProfileLayoutFix(lines, line.number - 1, diagnostic.code);
            if (fix !== undefined) byLine.set(line.number, { line: line.number, fix });
        } else if (diagnostic.code === DiagnosticCodes.RedundantCompositeKeyBraces || diagnostic.code === DiagnosticCodes.ImplicitAuthorizationConjunction) {
            const fix = diagnostic.code === DiagnosticCodes.RedundantCompositeKeyBraces ? redundantKeyBracesFix(source, lines, line.number - 1, diagnostic.code) : implicitAuthorizationFix(source, lines, line.number - 1, diagnostic.code);
            if (fix !== undefined) byLine.set(line.number, { line: line.number, fix });
        } else if (diagnostic.code === DiagnosticCodes.InlineJsonValue) {
            const unit = indentationUnit(lines, line.number - 1);
            const rewrite = rewriteInlineJson(line.raw, unit);
            if (rewrite !== undefined) {
                const ending = source.includes('\r\n') ? '\r\n' : '\n';
                byLine.set(line.number, { line: line.number, fix: { diagnosticCode: diagnostic.code, title: 'Write the value as an indented block', scope: 'occurrence', edits: [{ start: line.startOffset + rewrite.start, length: line.raw.length - rewrite.start, text: rewrite.text.replaceAll('\n', ending) }] } });
            }
        } else if (diagnostic.code === DiagnosticCodes.RedundantEventId && commentStart(line.raw) < 0) {
            const declaration = events.get(line.number);
            if (declaration?.id !== declaration?.name || declaration === undefined) continue;
            byLine.set(line.number, { line: line.number, fix: { diagnosticCode: diagnostic.code, title: 'Remove the redundant event id', scope: 'occurrence', edits: [{ start: line.startOffset, length: (lines[line.number]?.startOffset ?? source.length) - line.startOffset, text: '' }] },
                change: { node: declaration, replacement: { ...declaration, id: null } as EventSyntax } });
        }
    }
    const spellingCodes = [DiagnosticCodes.LegacyOptionalSuffix, DiagnosticCodes.LegacyComplianceMarker];
    const syntax = verificationShape(original);
    const verified = new Map<number, QuickFix | undefined>();
    let rangeVerdicts: Map<number, QuickFix> | undefined;
    const documentChecked = new Set<string>();
    const documentFixes = new Map<string, QuickFix>();
    const verify = (fix: QuickFix, change?: QuickFixCandidate['change']): QuickFix | undefined => {
        const candidate = applyQuickFixEdits(source, fix.edits);
        if (candidate === undefined) return undefined;
        const parsed = parseForAuthoring(candidate, undefined, options.placement);
        if (!acceptable(parsed) || verificationShape(parsed) !== (change === undefined ? syntax : verificationShape(original, [change]))) return undefined;
        return parsed.diagnostics.filter(diagnostic => diagnostic.code === fix.diagnosticCode).length === (counts.get(fix.diagnosticCode) ?? 0) - fix.edits.length ? fix : undefined;
    };
    const verifiedNames = new Map<number, QuickFix[]>();
    let productionFixes: ReadonlyMap<number, QuickFix> | undefined;
    const verifyName = ({ line, diagnosticCode }: { line: number; diagnosticCode?: string }): QuickFix[] => {
        const reported = nameFixes.get(line);
        const fix = reported ?? (diagnosticCode === DiagnosticCodes.UnknownEvent
            ? (productionFixes ??= unresolvedProductionFixes(original.value, lines)).get(line) : undefined);
        if (fix === undefined) return [];
        if (diagnosticCode !== undefined && fix.diagnosticCode !== diagnosticCode) return [];
        const existing = verifiedNames.get(line);
        if (existing !== undefined) return existing;
        const candidate = applyQuickFixEdits(source, fix.edits);
        const parsed = candidate === undefined ? undefined : parseForAuthoring(candidate, undefined, options.placement);
        const expected = (counts.get(fix.diagnosticCode) ?? 0) - (reported === undefined ? 0 : 1);
        const verified = parsed !== undefined && acceptable(parsed) && clearsNameDiagnostic(parsed.diagnostics, fix, line, expected) ? [fix] : [];
        verifiedNames.set(line, verified);
        return verified;
    };
    return (line, diagnosticCode) => {
        const requests = typeof line === 'number' || line === undefined ? undefined : line;
        const nameRepairs = (requests ?? (typeof line === 'number' ? [{ line, diagnosticCode }] : [])).flatMap(verifyName);
        if (!baselineAcceptable) return nameRepairs;
        const duplicateLines = requests === undefined
            ? typeof line === 'number' && (diagnosticCode === undefined || diagnosticCode === DiagnosticCodes.DuplicateComplianceMarker) ? [line] : []
            : requests.filter(request => request.diagnosticCode === DiagnosticCodes.DuplicateComplianceMarker).map(request => request.line);
        const duplicates = [...new Set(duplicateLines)].flatMap(number => {
            const fix = duplicateByLine.get(number);
            if (fix === undefined) return [];
            if (!duplicateVerdicts.has(number)) duplicateVerdicts.set(number, verify(fix));
            const verified = duplicateVerdicts.get(number);
            return verified === undefined ? [] : [verified];
        });
        const selectedCodes = spellingCodes.filter(code => requests === undefined ? diagnosticCode === undefined || diagnosticCode === code : requests.some(request => request.diagnosticCode === code));
        for (const code of selectedCodes.filter(code => !documentChecked.has(code))) {
            const candidates = [...byLine.values()].filter(candidate => candidate.fix.diagnosticCode === code);
            if (candidates.length > 0) {
                const fix = verify({ diagnosticCode: code, title: code === DiagnosticCodes.LegacyOptionalSuffix ? "Use 'optional' throughout this document" : 'Use bare pii and secret throughout this document', scope: 'document', edits: candidates.flatMap(candidate => candidate.fix.edits) });
                if (fix !== undefined) documentFixes.set(code, fix);
            }
            documentChecked.add(code);
        }
        const documents = selectedCodes.flatMap(code => documentFixes.has(code) ? [documentFixes.get(code)!] : []);
        if (requests !== undefined) {
            if (rangeVerdicts === undefined) {
                rangeVerdicts = new Map();
                // Source order gives ordered, non-overlapping edits without sorting. Recipes replace
                // distinct nodes/lines; the batch must preserve every other modeled member and remove
                // exactly the expected diagnostics before any of its occurrence edits can be offered.
                const candidates = lines.flatMap(line => byLine.has(line.number) ? [byLine.get(line.number)!] : []);
                const edits = candidates.flatMap(candidate => candidate.fix.edits);
                const candidateSource = applyQuickFixEdits(source, edits);
                if (edits.length > 0 && candidateSource !== undefined) {
                    const parsed = parseForAuthoring(candidateSource, undefined, options.placement);
                    const changes = candidates.flatMap(candidate => candidate.change === undefined ? [] : [candidate.change]);
                    if (acceptable(parsed) && verificationShape(parsed) === verificationShape(original, changes)) {
                        const remaining = new Map<string, number>();
                        const removed = new Map<string, number>();
                        for (const diagnostic of parsed.diagnostics) remaining.set(diagnostic.code, (remaining.get(diagnostic.code) ?? 0) + 1);
                        for (const candidate of candidates) removed.set(candidate.fix.diagnosticCode, (removed.get(candidate.fix.diagnosticCode) ?? 0) + candidate.fix.edits.length);
                        if ([...removed].every(([code, count]) => (remaining.get(code) ?? 0) === (counts.get(code) ?? 0) - count)) {
                            for (const candidate of candidates) rangeVerdicts.set(candidate.line, candidate.fix);
                        }
                    }
                }
            }
            const selected = new Map<number, QuickFix>();
            for (const request of requests) {
                const fix = rangeVerdicts.get(request.line);
                if (fix?.diagnosticCode === request.diagnosticCode) selected.set(request.line, fix);
            }
            return [...selected.values(), ...nameRepairs, ...duplicates, ...documents];
        }
        const occurrenceLine = typeof line === 'number' ? line : undefined;
        const selected = occurrenceLine === undefined ? undefined : byLine.get(occurrenceLine);
        let occurrenceFix: QuickFix | undefined;
        if (selected !== undefined && occurrenceLine !== undefined && (diagnosticCode === undefined || selected.fix.diagnosticCode === diagnosticCode)) {
            if (!verified.has(occurrenceLine)) {
                if (verified.size === 32) verified.delete(verified.keys().next().value!);
                verified.set(occurrenceLine, verify(selected.fix, selected.change));
            }
            occurrenceFix = verified.get(occurrenceLine);
        }
        return [...(occurrenceFix === undefined ? [] : [occurrenceFix]), ...nameRepairs, ...duplicates, ...documents];
    };
}

// PLAY0791 is reported on the `ui profile` line. The canonical form is `root template <Name>`; beside a root template the legacy line is ignored, so it is removed.
function legacyProfileLayoutFix(lines: readonly { readonly number: number; readonly raw: string; readonly startOffset: number }[], headerIndex: number, diagnosticCode: string): QuickFix | undefined {
    const indentOf = (raw: string): number => /^\s*/.exec(raw)![0].length;
    const headerIndent = indentOf(lines[headerIndex].raw);
    let layout: { readonly index: number; readonly indent: number } | undefined;
    let hasRoot = false;
    for (let index = headerIndex + 1; index < lines.length; index++) {
        const raw = lines[index].raw;
        if (raw.trim().length === 0) continue;
        if (indentOf(raw) <= headerIndent) break;
        if (layout === undefined && /^\s*layout\s+[A-Za-z_]\w*\s*$/.test(raw)) layout = { index, indent: indentOf(raw) };
        if (/^\s*root\s+template(\s|$)/.test(raw)) hasRoot = true;
    }
    if (layout === undefined) return undefined;
    const line = lines[layout.index];
    return hasRoot
        ? { diagnosticCode, title: 'Remove the ignored layout line', scope: 'occurrence', edits: [{ start: line.startOffset, length: (lines[layout.index + 1]?.startOffset ?? line.startOffset + line.raw.length) - line.startOffset, text: '' }] }
        : { diagnosticCode, title: "Use 'root template' instead of 'layout'", scope: 'occurrence', edits: [{ start: line.startOffset + layout.indent, length: 'layout'.length, text: 'root template' }] };
}

type QuickFixLine = { readonly number: number; readonly raw: string; readonly indent: number; readonly content: string; readonly startOffset: number };

// The step one level of the document indents by, read from the nearest shallower line above; two spaces otherwise.
function indentationUnit(lines: readonly QuickFixLine[], index: number): string {
    const indent = lines[index].indent;
    const parent = lines.slice(0, index).reverse().find(line => line.content.length > 0 && line.indent < indent);
    return ' '.repeat(parent === undefined ? 2 : indent - parent.indent);
}

// One edit from the opening brace to the end of the closing line, so the fix removes exactly one diagnostic. A closing brace that carries a comment is left alone.
function redundantKeyBracesFix(source: string, lines: readonly QuickFixLine[], keyIndex: number, diagnosticCode: string): QuickFix | undefined {
    const key = lines[keyIndex];
    if (!key.content.endsWith('{')) return undefined;
    const brace = key.indent + key.content.length - 1;
    const prefix = key.raw.slice(0, brace).trimEnd().length;
    for (let index = keyIndex + 1; index < lines.length; index++) {
        const candidate = lines[index];
        if (candidate.content.length === 0 || candidate.indent > key.indent) continue;
        if (candidate.indent !== key.indent || candidate.content !== '}' || candidate.raw.trim() !== '}') return undefined;
        const next = lines[index + 1];
        const keep = source.slice(key.startOffset + key.raw.length, candidate.startOffset);
        const text = key.raw.slice(brace + 1) + (next === undefined ? keep.replace(/\r?\n$/, '') : keep);
        const start = key.startOffset + prefix;
        return { diagnosticCode, title: 'Remove the redundant composite key braces', scope: 'occurrence', edits: [{ start, length: (next?.startOffset ?? source.length) - start, text }] };
    }
    return undefined;
}

// One edit from the first to the last operand that needs an 'and', so the fix removes exactly one diagnostic.
function implicitAuthorizationFix(source: string, lines: readonly QuickFixLine[], authorizeIndex: number, diagnosticCode: string): QuickFix | undefined {
    const first = lines[authorizeIndex];
    if (!first.content.startsWith('authorize')) return undefined;
    const found: { index: number; length: number }[] = [];
    let previous: string | undefined;
    const visit = (line: QuickFixLine, from: number): void => {
        const result = implicitConjunctionTokens(line.content.slice(from), previous);
        previous = result.previous;
        for (const token of result.tokens) found.push({ index: line.startOffset + line.indent + from + token.index, length: token.length });
    };
    visit(first, 'authorize'.length);
    for (let index = authorizeIndex + 1; index < lines.length; index++) {
        const line = lines[index];
        if (line.content.length === 0) continue;
        if (line.indent <= first.indent || !isAuthorizeContinuation(line.content)) break;
        visit(line, 0);
    }
    if (found.length === 0) return undefined;
    const last = found[found.length - 1];
    const text = found.map((token, index) => 'and ' + source.slice(token.index, index < found.length - 1 ? found[index + 1].index : token.index + token.length)).join('');
    return { diagnosticCode, title: "Write 'and' between the adjacent authorize policies", scope: 'occurrence', edits: [{ start: found[0].index, length: last.index + last.length - found[0].index, text }] };
}

function duplicateComplianceMarkerEdit(raw: string, startOffset: number): QuickFixEdit | undefined {
    const header = pattern('^(\\s*concept\\s+\\w+\\s*:\\s*\\w+)((?:[^\\S\\r\\n]+@?\\w+)*)').exec(raw);
    if (header === null) return undefined;
    const suffix = header[2];
    const seen = new Set<string>();
    const text = suffix.replace(new RegExp(pattern('[^\\S\\r\\n]+(@?\\w+)').source, 'gu'), (token, marker: string) => {
        const wire = complianceWireName(marker);
        if (seen.has(wire)) return '';
        seen.add(wire);
        return token;
    });
    return text === suffix ? undefined : { start: startOffset + header[1].length, length: suffix.length, text };
}

function complianceMarkerEdit(raw: string, startOffset: number): QuickFixEdit | undefined {
    // Restrict rewriting to the suffix or leading directive marker, never comments or quoted reasons.
    const header = pattern('^(\\s*concept\\s+\\w+\\s*:\\s*\\w+)((?:[^\\S\\r\\n]+@?\\w+)*)').exec(raw);
    if (header !== null) {
        const suffix = header[2];
        const text = suffix.replace(/@pii\b|@?sensitive\b/g, marker => marker === '@pii' ? 'pii' : 'secret');
        return text === suffix ? undefined : { start: startOffset + header[1].length, length: suffix.length, text };
    }
    const directive = pattern('^(\\s*)(@pii|@?sensitive)\\b').exec(raw);
    return directive === null ? undefined : { start: startOffset + directive[1].length, length: directive[2].length, text: directive[2] === '@pii' ? 'pii' : 'secret' };
}

function verificationShape(parsed: ReturnType<typeof parseForAuthoring>, changes: readonly NonNullable<QuickFixCandidate['change']>[] = []): string {
    // Compare every modeled member (including trigger data), ignoring only source locations. A recipe
    // may replace only its original node; no other id or destination is normalized away.
    const replacements = new Map(changes.map(change => [change.node, change.replacement]));
    return JSON.stringify([parsed.value, parsed.triggerData], (key, value: unknown) => ['location', 'usesLocation', 'targetLocation'].includes(key) ? undefined : replacements.get(value as NonNullable<QuickFixCandidate['change']>['node']) ?? value);
}

// One forward pass; applying N edits by repeatedly slicing the document would be quadratic.
function clearsNameDiagnostic(diagnostics: readonly Diagnostic[], fix: QuickFix, line: number, expected: number): boolean {
    const remaining = diagnostics.filter(diagnostic => diagnostic.code === fix.diagnosticCode);
    return remaining.length === expected && !remaining.some(diagnostic => diagnostic.location.line === line);
}

function nameSuggestion(diagnostic: Diagnostic): RegExpMatchArray | null {
    if (!suggestedNameCodes.has(diagnostic.code)) return null;
    return /^(?:Unknown (?:(?:primitive )?type|event)|Read model '[^']+' member '[^']+' references unsupported type) '([\w.]+)'[^\n]*; did you mean '([\w.]+)'\?/u.exec(diagnostic.message);
}

function suggestedNameFix(diagnostic: Diagnostic, line: ReturnType<typeof splitLines>[number]): QuickFix | undefined {
    const suggestion = nameSuggestion(diagnostic);
    if (suggestion === null) return undefined;
    const [, unknown, replacement] = suggestion;
    const column = diagnostic.location.column - 1;
    const authored = line.raw.slice(column);
    if (diagnostic.code === DiagnosticCodes.UnknownEvent) return eventNameFix(authored, line.startOffset + column, unknown, replacement);
    const prefix = diagnostic.code === DiagnosticCodes.UnknownPrimitiveType
        ? /^concept\s+\S+\s*:\s*/u
        : diagnostic.code === DiagnosticCodes.UnknownType ? /^\S+\s+/u : /^/u;
    const offset = prefix.exec(authored)?.[0].length ?? authored.length;
    const type = /^([\w.]+)/u.exec(authored.slice(offset));
    if (type?.[1] !== unknown) return undefined;
    const start = line.startOffset + column + offset;
    return { diagnosticCode: diagnostic.code, title: `Use type '${replacement}'`, scope: 'occurrence', edits: [{ start, length: unknown.length, text: replacement }] };
}

// Editors report missing produced events even when public-event validation is not needed.
function unresolvedProductionFixes(application: ReturnType<typeof parseForAuthoring>['value'], lines: ReturnType<typeof splitLines>): ReadonlyMap<number, QuickFix> {
    const resolver = new AuthoringProductionResolver(application);
    const names = resolver.declarations.filter(declaration => declaration.kind === AuthoringProductionKind.Event).map(declaration => declaration.name);
    const imported = new Set(application.imports.flatMap(entry => [entry.qualifiedName, entry.qualifiedName.split('.').at(-1)!]));
    const repairs = new Map<number, QuickFix>();
    for (const { slice } of resolver.slices) {
        for (const production of slice.commands.flatMap(command => command.produces)) {
            if (production.inlineOperation != null || imported.has(production.event) || resolver.resolve(production.event, slice).kind !== AuthoringProductionKind.Unresolved) continue;
            const replacement = suggestName(production.event, names);
            if (replacement == null || resolver.resolve(replacement, slice).kind !== AuthoringProductionKind.Event) continue;
            const line = lines[production.location.line - 1];
            const fix = eventNameFix(line.raw, line.startOffset, production.event, replacement);
            if (fix !== undefined) repairs.set(line.number, fix);
        }
    }
    return repairs;
}

function eventNameFix(authored: string, offset: number, unknown: string, replacement: string): QuickFix | undefined {
    const matches = [...authored.matchAll(/[\w.]+/gu)].filter(match => match[0] === unknown);
    if (matches.length !== 1) return undefined;
    const start = offset + matches[0].index;
    return { diagnosticCode: DiagnosticCodes.UnknownEvent, title: `Use event '${replacement}'`, scope: 'occurrence', edits: [{ start, length: unknown.length, text: replacement }] };
}

export function applyQuickFixEdits(source: string, edits: readonly QuickFixEdit[]): string | undefined {
    const parts: string[] = [];
    let end = 0;
    for (const edit of edits) {
        if (edit.start < end || edit.start < 0 || edit.length < 0 || edit.start + edit.length > source.length) return undefined;
        parts.push(source.slice(end, edit.start), edit.text);
        end = edit.start + edit.length;
    }
    parts.push(source.slice(end));
    return parts.join('');
}

function isChoiceRequest(code?: string) {
    return code === undefined || code === DiagnosticCodes.ConflictingInputChoice;
}

function preparePropertyChoiceQuickFixes(source: string, options: Pick<QuickFixOptions, 'placement' | 'path' | 'documents'>): (line?: number) => QuickFix[] {
    const code = DiagnosticCodes.ConflictingInputChoice;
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
    // Until requested, store each conflict's binding line rather than reparsing its two candidates.
    const offers = new Map<number, number | QuickFix[]>();
    new PropertyChoiceWalker(host => {
        if (host.kind !== 'ToolbarItemSyntax') return;
        for (const { location, property } of host.choices!) {
            if (location.path !== path || !conflicts.has(location.line)) continue;
            const bindings = host.parameters.filter(parameter => parameter.name === property);
            if (bindings.length === 1) offers.set(location.line, bindings[0].location.line);
        }
    }).visitApplication(original.value);

    function removeLine(diagnosticLine: number, number: number, title: string): QuickFix | undefined {
        const line = lines[number - 1];
        if (line === undefined || commentStart(line.raw) >= 0) return undefined;
        const start = line.startOffset;
        const end = lines[number]?.startOffset ?? source.length;
        // These offsets come from the same split buffer, so the candidate is exactly this one deletion.
        if (!analyze(source.slice(0, start) + source.slice(end)).success) return undefined;
        return { line: diagnosticLine, diagnosticCode: code, title, scope: 'occurrence', edits: [{ start, length: end - start, text: '' }] };
    }

    function fixesAt(line: number): QuickFix[] {
        const binding = offers.get(line);
        if (typeof binding !== 'number') return binding ?? [];
        const fixes = [
            removeLine(line, line, 'Remove the choice and keep the parameter binding'),
            removeLine(line, binding, 'Remove the parameter binding and keep the choice'),
        ].filter(fix => fix !== undefined);
        offers.set(line, fixes);
        return fixes;
    }
    return line => line === undefined ? [...offers.keys()].flatMap(fixesAt) : fixesAt(line);
}
