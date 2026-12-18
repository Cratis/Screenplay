// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { InteractionActionSyntax, OpenScreenDialogActionSyntax } from '../Syntax/Interactions';
import type { QuerySyntax } from '../Syntax/Queries';
import type { ScreenDirectiveSyntax, ScreenSyntax, ScreenToolbarSyntax } from '../Syntax/Screens';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import type { SliceSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { matchingReferences, screenDirectives, type ScopedScreen } from './ScreenReferenceDeclarations';

const queriesOf = (slice: SliceSyntax) => slice.queries;

interface DialogKey {
    readonly key: string;
    readonly query: string;
    readonly scope: readonly string[];
}

export class ScreenDialogTargetValidator {
    private adoptionKeys?: ReadonlyMap<ScreenSyntax, readonly DialogKey[]>;

    constructor(private readonly screens: readonly ScopedScreen[], private readonly declarations: RefusalDeclarations, private readonly context: ParserContext) {}

    validateFreeScreens(): void {
        for (const { screen, scope, inSlice } of this.screens) {
            if (!inSlice) new DialogOpeners(this, scope).visitScreen(screen);
        }
    }

    validateActions(actions: readonly InteractionActionSyntax[], scope: readonly string[]): void {
        const walker = new DialogOpeners(this, scope);
        for (const action of actions) walker.visitInteractionAction(action);
    }

    validateOpen(action: OpenScreenDialogActionSyntax, scope: readonly string[]): void {
        this.validate(action.screen, action.arguments, scope, action.location);
    }

    validateToolbar(toolbar: ScreenToolbarSyntax, scope: readonly string[]): void {
        for (const item of toolbar.items) {
            if (item.syntaxKind === 'ScreenDialog') this.validate(item.target, item.parameters, scope, item.location);
        }
    }

    private validate(name: string, bindings: readonly { name: string; location: SourceLocation }[], scope: readonly string[], location: SourceLocation): void {
        const matches = matchingReferences(name, scope, this.screens);
        if (matches.length !== 1) {
            this.context.warning(DiagnosticCodes.UnknownDialogScreen, `Dialog target '${name}' does not resolve to exactly one screen - name or qualify the target screen`, location);
            return;
        }
        const target = matches[0];
        const fits = target.screen.fits ?? [];
        if (fits.length > 0 && !fits.includes('Dialog')) this.context.error(DiagnosticCodes.DialogScreenNotFitted, `Screen '${name}' does not fit dialog`, location);

        const keys = this.targetKeys(target);
        for (const [key, sources] of keys) {
            if (sources.length < 2) continue;
            const queries = new Set<QuerySyntax>();
            for (const source of sources) {
                const query = this.declarations.resolveInScope(source.query, source.scope, queriesOf)?.node;
                if (query?.by?.name === key) queries.add(query);
            }
            if (queries.size > 1) this.context.error(DiagnosticCodes.UnknownDialogScreenParameter,
                `Dialog target '${name}' uses key '${key}' for more than one query - each dialog key must identify one query argument`, location);
        }
        this.validateBindings(name, keys, bindings, location);
    }

    private targetKeys(target: ScopedScreen): ReadonlyMap<string, readonly DialogKey[]> {
        const keys = new Map<string, DialogKey[]>();
        const add = (source: DialogKey) => {
            const sources = keys.get(source.key);
            if (sources === undefined) keys.set(source.key, [source]); else sources.push(source);
        };
        for (const directive of screenDirectives(target.screen.directives)) {
            if (directive.kind === 'ScreenDataSyntax' && directive.by !== null) add({ key: directive.by, query: directive.query, scope: target.scope });
        }
        if (!target.inSlice) {
            this.adoptionKeys ??= this.collectAdoptionKeys();
            for (const provision of this.adoptionKeys.get(target.screen) ?? []) add(provision);
        }
        return keys;
    }

    private collectAdoptionKeys(): ReadonlyMap<ScreenSyntax, readonly DialogKey[]> {
        const result = new Map<ScreenSyntax, DialogKey[]>();
        for (const { slice, scope } of this.declarations.slices) {
            for (const adoption of slice.usedScreens ?? []) {
                const matches = matchingReferences(adoption.screen, scope, this.screens);
                if (matches.length !== 1 || matches[0].inSlice) continue;
                const { screen } = matches[0];
                const keys = adoption.provisions.flatMap(provision => provision.by === null ? [] : [{ key: provision.by, query: provision.query, scope }]);
                const existing = result.get(screen);
                if (existing === undefined) result.set(screen, keys); else existing.push(...keys);
            }
        }
        return result;
    }

    private validateBindings(target: string, required: ReadonlyMap<string, readonly DialogKey[]>, bindings: readonly { name: string; location: SourceLocation }[], location: SourceLocation): void {
        const bound = new Set<string>();
        for (const binding of bindings) {
            if (!required.has(binding.name)) this.context.error(DiagnosticCodes.UnknownDialogScreenParameter, `Screen '${target}' is not keyed by '${binding.name}'`, binding.location);
            else if (bound.has(binding.name)) this.context.error(DiagnosticCodes.UnknownDialogScreenParameter, `Screen dialog parameter '${binding.name}' is bound more than once`, binding.location);
            else bound.add(binding.name);
        }
        for (const missing of [...required.keys()].filter(key => !bound.has(key)).sort()) {
            this.context.error(DiagnosticCodes.MissingDialogScreenParameter, `Opening screen '${target}' as a dialog requires a binding for '${missing}'`, location);
        }
    }
}

class DialogOpeners extends ScreenplaySyntaxWalker {
    constructor(private readonly validator: ScreenDialogTargetValidator, private readonly scope: readonly string[]) { super(); }

    override visitOpenScreenDialogAction(action: OpenScreenDialogActionSyntax): void {
        this.validator.validateOpen(action, this.scope);
    }

    override visitScreenDirective(directive: ScreenDirectiveSyntax): void {
        if (directive.kind === 'ScreenToolbarSyntax') this.validator.validateToolbar(directive, this.scope);
        super.visitScreenDirective(directive);
    }
}
