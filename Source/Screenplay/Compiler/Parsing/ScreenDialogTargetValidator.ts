// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { BehaviorSyntax, InteractionBindingSyntax, OpenScreenDialogActionSyntax } from '../Syntax/Interactions';
import type { ScreenDirectiveSyntax, ScreenToolbarSyntax } from '../Syntax/Screens';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import type { ApplicationSyntax, FeatureSyntax, SliceSyntax } from '../Syntax/Structure';
import type { SyntaxNode } from '../Syntax/SyntaxNode';
import type { ParserContext } from './ParserContext';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { referenceDirectives, resolveScreen, ScopedScreen } from './ScopedScreens';
import { dialogNamedBehaviors, structuralDialogBindings } from './StructuralDialogBindings';

interface DialogKey {
    readonly name: string;
    readonly query: string;
    readonly scope: readonly string[];
}

const queriesOf = (slice: SliceSyntax) => slice.queries;
const noParameters: ReadonlySet<string> = new Set();

export function validateScreenDialogTargets(application: ApplicationSyntax, declarations: RefusalDeclarations, screens: readonly ScopedScreen[], context: ParserContext): void {
    const validator = new DialogTargets(declarations, screens, context);
    for (const behavior of dialogNamedBehaviors(application)) validator.behavior(behavior, [], new Set(behavior.parameters.map(parameter => parameter.name)));
    for (const layout of application.layouts ?? []) for (const behavior of layout.behaviors ?? []) validator.behavior(behavior, []);
    const features = (nodes: readonly FeatureSyntax[], parent: readonly string[]): void => {
        for (const feature of nodes) {
            const scope = [...parent, feature.name];
            for (const binding of structuralDialogBindings(feature).inline) validator.behavior(binding, scope);
            features(feature.features, scope);
        }
    };
    for (const module of application.modules) {
        const scope = [module.name];
        const structural = structuralDialogBindings(module);
        for (const behavior of structural.inline) validator.behavior(behavior, scope);
        for (const template of [...(module.screenTemplates ?? []), ...(module.dialogTemplates ?? [])]) {
            for (const behavior of template.behaviors ?? []) validator.behavior(behavior, scope);
        }
        for (const form of structural.forms) for (const behavior of form.behaviors) validator.behavior(behavior, scope);
        features(module.features, scope);
    }
    for (const { screen, scope, inSlice } of screens) {
        if (inSlice) for (const directive of referenceDirectives(screen.directives)) validator.directive(directive, scope);
    }
    for (const { screen, scope, inSlice } of screens) {
        if (!inSlice) new Openers(validator, scope).visitScreen(screen);
    }
}

class DialogTargets {
    constructor(private readonly declarations: RefusalDeclarations, private readonly screens: readonly ScopedScreen[], private readonly context: ParserContext) {}

    behavior(behavior: BehaviorSyntax, scope: readonly string[], parameters = noParameters): void {
        const visitor = new Openers(this, scope, parameters);
        for (const binding of behavior.bindings) this.binding(binding, visitor);
    }

    private binding(binding: InteractionBindingSyntax, visitor: Openers): void {
        binding.actions.forEach(action => visitor.visitInteractionAction(action));
        for (const alternative of binding.alternatives) visitor.visitInteractionAlternative(alternative);
        if (binding.otherwise !== null) visitor.visitInteractionOtherwise(binding.otherwise);
    }

    directive(directive: ScreenDirectiveSyntax, scope: readonly string[]): void {
        switch (directive.kind) {
            case 'ScreenBehaviorSyntax':
                this.behavior(directive.behavior, scope);
                break;
            case 'ScreenToolbarSyntax':
                this.toolbar(directive, scope);
                break;
            case 'ScreenComponentSyntax': {
                const visitor = new Openers(this, scope);
                for (const behavior of directive.behaviors ?? []) {
                    for (const binding of behavior.bindings) {
                        if (binding.alternatives.length === 0) binding.actions.forEach(action => visitor.visitInteractionAction(action));
                    }
                    for (const binding of behavior.bindings) {
                        if (binding.alternatives.length > 0) this.binding(binding, visitor);
                    }
                }
                break;
            }
            case 'ScreenTableSyntax':
                for (const behavior of directive.behaviors ?? []) this.behavior(behavior, scope);
                break;
        }
    }

    open(action: OpenScreenDialogActionSyntax, scope: readonly string[]): void {
        this.validate(action.screen, action.arguments, scope, action.location);
    }

    toolbar(toolbar: ScreenToolbarSyntax, scope: readonly string[]): void {
        for (const item of toolbar.items) {
            if (item.syntaxKind === 'ScreenDialog') this.validate(item.target, item.parameters, scope, item.location);
        }
    }

    private validate(name: string, bindings: readonly { name: string; location: SourceLocation }[], scope: readonly string[], location: SourceLocation): void {
        const entry = resolveScreen(name, scope, this.screens);
        if (entry === undefined) {
            this.context.warning(DiagnosticCodes.UnknownDialogScreen, `Dialog target '${name}' does not resolve to exactly one screen - name or qualify the target screen`, location);
            return;
        }
        if (entry.screen.fits?.length && !entry.screen.fits.includes('Dialog')) {
            this.context.error(DiagnosticCodes.DialogScreenNotFitted, `Screen '${name}' does not fit dialog`, location);
        }
        const groups = new Map<string, DialogKey[]>();
        for (const key of this.keys(entry)) {
            const group = groups.get(key.name);
            if (group === undefined) groups.set(key.name, [key]); else group.push(key);
        }
        for (const [key, sources] of groups) {
            if (sources.length < 2) continue;
            const queries = new Set(sources.flatMap(source => {
                const query = this.declarations.resolveInScope(source.query, source.scope, queriesOf)?.node;
                return query?.by?.name === key ? [query] : [];
            }));
            if (queries.size > 1) {
                this.context.error(DiagnosticCodes.UnknownDialogScreenParameter, `Dialog target '${name}' uses key '${key}' for more than one query - each dialog key must identify one query argument`, location);
            }
        }
        const bound = new Set<string>();
        for (const binding of bindings) {
            if (!groups.has(binding.name)) this.context.error(DiagnosticCodes.UnknownDialogScreenParameter, `Screen '${name}' is not keyed by '${binding.name}'`, binding.location);
            else if (bound.has(binding.name)) this.context.error(DiagnosticCodes.UnknownDialogScreenParameter, `Screen dialog parameter '${binding.name}' is bound more than once`, binding.location);
            else bound.add(binding.name);
        }
        for (const missing of [...groups.keys()].filter(key => !bound.has(key)).sort()) {
            this.context.error(DiagnosticCodes.MissingDialogScreenParameter, `Opening screen '${name}' as a dialog requires a binding for '${missing}'`, location);
        }
    }

    private *keys(entry: ScopedScreen): Generator<DialogKey> {
        for (const directive of referenceDirectives(entry.screen.directives)) {
            if (directive.kind === 'ScreenDataSyntax' && directive.by !== null) yield { name: directive.by, query: directive.query, scope: entry.scope };
        }
        if (entry.inSlice) return;
        for (const { slice, scope } of this.declarations.slices) {
            for (const adoption of slice.usedScreens ?? []) {
                if (resolveScreen(adoption.screen, scope, this.screens)?.screen !== entry.screen) continue;
                for (const provision of adoption.provisions) {
                    if (provision.by !== null) yield { name: provision.by, query: provision.query, scope };
                }
            }
        }
    }
}

class Openers extends ScreenplaySyntaxWalker {
    constructor(private readonly targets: DialogTargets, private readonly scope: readonly string[], private readonly parameters = noParameters) { super(); }

    override visitNode(node: SyntaxNode): void {
        if (node.kind === 'ScreenToolbarSyntax') this.targets.toolbar(node as ScreenToolbarSyntax, this.scope);
    }

    override visitOpenScreenDialogAction(action: OpenScreenDialogActionSyntax): void {
        if (!this.parameters.has(action.screen)) this.targets.open(action, this.scope);
    }
}
