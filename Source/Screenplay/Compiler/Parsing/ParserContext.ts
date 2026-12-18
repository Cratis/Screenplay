// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticArgument } from '../Diagnostics/DiagnosticArgument';
import { Diagnostic } from '../Diagnostics/Diagnostic';
import { guidanceFor } from '../Diagnostics/DiagnosticGuidance';
import { CommandStreamCandidates } from './CommandStreamCandidates';
import { SourceLocation, sourceLocation } from '../Diagnostics/SourceLocation';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { PropertySyntax } from '../Syntax/Declarations';
import { legacySourceOptions, SourceOptions } from '../Syntax/SourceOptions';
import { ApplicationSyntax } from '../Syntax/Structure';
import { InputUse } from './InputUses';
import { ContinuationValueUse } from './ContinuationValueUse';
import { GuardedInteractionBinding, InteractionAncestor } from './InteractionAlternatives';
import { InteractionBehavior } from './InteractionBehavior';
import { InteractionUse } from './InteractionUse';
import { LineReader } from './LineReader';
import { SourceLine } from './SourceLine';

// What every parser shares while it reads one document: the line reader, the diagnostics found so far and
// the file the document came from.
export class ParserContext {
    readonly #diagnostics: Diagnostic[] = [];
    #productions?: WeakMap<ApplicationSyntax, AuthoringProductionResolver>;
    // Authoring verification needs these committed values even though SyntaxJson omits them.
    readonly triggerData: PropertySyntax[] = [];
    readonly inputUses: InputUse[] = [];
    readonly continuationValues: ContinuationValueUse[] = [];
    readonly guardedInteractions: GuardedInteractionBinding[] = [];
    readonly interactionBehaviors: InteractionBehavior[] = [];
    readonly interactionUses: InteractionUse[] = [];
    interactionAncestors: ReadonlyMap<number, readonly InteractionAncestor[]> = new Map();
    scope: readonly string[] = [];
    readonly languages: ReadonlySet<string>;
    sourceOptions: SourceOptions = legacySourceOptions;
    authoredDeclarations = false;
    deferIdentityValidation = false;
    streamCandidates?: CommandStreamCandidates;
    // The context a quiet value context reports through when a diagnostic must still reach the document.
    reportingContext: ParserContext = this;

    // Structural enrichment of formerly opaque Legacy fields must not add diagnostics. Exact operands
    // use the owning context so representability failures cannot turn into successful opaque syntax.
    get valueContext(): ParserContext {
        if (this.sourceOptions.numericMode === 'exact') return this;
        const context = new ParserContext(this.reader, this.path, this.languages);
        context.sourceOptions = this.sourceOptions;
        context.reportingContext = this.reportingContext;
        return context;
    }

    constructor(readonly reader: LineReader, readonly path?: string, languages: ReadonlySet<string> = new Set(['csharp', 'java', 'typescript', 'react', 'html', 'sql'])) {
        this.languages = languages;
    }

    // Share the declaration inventory within one validation pass, not with callers that might edit syntax.
    productions(application: ApplicationSyntax): AuthoringProductionResolver {
        const productions = this.#productions ??= new WeakMap<ApplicationSyntax, AuthoringProductionResolver>();
        let resolver = productions.get(application);
        if (resolver === undefined) {
            resolver = new AuthoringProductionResolver(application);
            productions.set(application, resolver);
        }
        return resolver;
    }

    get start(): SourceLocation {
        return sourceLocation(1, 1, this.path);
    }

    get diagnostics(): readonly Diagnostic[] {
        // Directive-shaped lines nobody claimed as a field are errors, wherever they sit.
        if (this.nestedNumericDirectives.size > 0 && this.sourceOptions.numericMode !== 'legacy' && this.reader.atEnd) {
            this.#diagnostics.push(...[...this.nestedNumericDirectives].sort((first, second) => first[0] - second[0]).map(entry => entry[1]));
            this.nestedNumericDirectives.clear();
        }
        return this.#diagnostics;
    }

    // Directive-shaped lines below the top level, keyed by line number, still unclaimed as a field.
    nestedNumericDirectives = new Map<number, Diagnostic>();

    claimField(line: SourceLine): void {
        this.nestedNumericDirectives.delete(line.number);
    }

    information(code: string, message: string, location: SourceLocation, arguments_: Readonly<Record<string, DiagnosticArgument>> = {}): void {
        this.report({ severity: 'information', code, message, location, arguments: arguments_ });
    }

    error(code: string, message: string, location: SourceLocation, arguments_: Readonly<Record<string, DiagnosticArgument>> = {}): void {
        this.report({ severity: 'error', code, message, location, arguments: arguments_ });
    }

    warning(code: string, message: string, location: SourceLocation, arguments_: Readonly<Record<string, DiagnosticArgument>> = {}): void {
        this.report({ severity: 'warning', code, message, location, arguments: arguments_ });
    }

    report(diagnostic: Diagnostic): void {
        const guidance = diagnostic.guidance ?? guidanceFor(diagnostic.code);
        this.#diagnostics.push(guidance === undefined ? diagnostic : { ...diagnostic, guidance });
    }

    // Withdraws the diagnostics of a code reported at a location, once a later check knows the report was premature.
    // The message must quote the text, so a sibling report at the same location stays.
    withdraw(code: string, location: SourceLocation, quoted: string): void {
        for (let index = this.#diagnostics.length - 1; index >= 0; index--) {
            const diagnostic = this.#diagnostics[index];
            if (diagnostic.code === code && diagnostic.message.includes(quoted) && diagnostic.location.path === location.path && diagnostic.location.line === location.line && diagnostic.location.column === location.column) this.#diagnostics.splice(index, 1);
        }
    }

    // The next significant line when it is indented deeper than its parent - that is, when it belongs to
    // the parent's body under the offside rule.
    peekChild(parentIndent: number, view?: (line: SourceLine) => SourceLine): SourceLine | undefined {
        const line = this.reader.peekSignificant(view);
        return line !== undefined && line.indent > parentIndent ? line : undefined;
    }

    // Skips the body of a construct, the way the C# parser does after reporting it.
    skipBlock(parentIndent: number, view?: (line: SourceLine) => SourceLine): void {
        while (this.peekChild(parentIndent, view) !== undefined) {
            this.reader.takeSignificant(view);
        }
    }

    // Skips the body of a construct this compiler deliberately does not model. Unlike skipBlock it steps
    // over fenced code blocks whole, because a fenced line may be indented less than the block it is in -
    // reading it as significant would end the skip early and misread the code as Screenplay.
    skipOpaqueBlock(parentIndent: number): void {
        let child = this.peekChild(parentIndent);
        while (child !== undefined) {
            this.reader.takeSignificant();
            if (child.content.startsWith('```')) {
                this.skipFencedBody();
            }
            child = this.peekChild(parentIndent);
        }
    }

    // Takes the raw lines of a fenced block up to and including its closing fence.
    skipFencedBody(): void {
        for (let line = this.reader.takeRaw(); line !== undefined; line = this.reader.takeRaw()) {
            if (line.raw.trim() === '```') {
                return;
            }
        }
    }
}
