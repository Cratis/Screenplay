// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { BehaviorSyntax, InteractionBindingSyntax, OpenDialogActionSyntax, OpenScreenDialogActionSyntax } from '../Syntax/Interactions';
import type { ScreenDirectiveSyntax, ScreenToolbarSyntax } from '../Syntax/Screens';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import type { ApplicationSyntax, FeatureSyntax } from '../Syntax/Structure';
import type { SyntaxNode } from '../Syntax/SyntaxNode';
import type { ParserContext } from './ParserContext';
import { referenceDirectives, ScopedScreen } from './ScopedScreens';
import { ScreenTargetKeys } from './ScreenTargetKeys';
import { dialogNamedBehaviors, structuralDialogBindings } from './StructuralDialogBindings';

interface DialogKey {
    readonly name: string;
    readonly query: string;
    readonly scope: readonly string[];
}

const noParameters: ReadonlySet<string> = new Set();

export function validateScreenDialogTargets(application: ApplicationSyntax, targets: ScreenTargetKeys, screens: readonly ScopedScreen[], context: ParserContext): void {
    const validator = new DialogTargets(targets, context);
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
    constructor(private readonly targets: ScreenTargetKeys, private readonly context: ParserContext) {}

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

    openTemplate(action: OpenDialogActionSyntax): void {
        this.warnUnexportedParameters(action.dialogTemplate, action.arguments);
    }

    toolbar(toolbar: ScreenToolbarSyntax, scope: readonly string[]): void {
        for (const item of toolbar.items) {
            if (item.syntaxKind === 'Dialog') this.warnUnexportedParameters(item.target, item.parameters);
            if (item.syntaxKind === 'ScreenDialog') this.validate(item.target, item.parameters, scope, item.location);
        }
    }

    private warnUnexportedParameters(template: string, parameters: readonly { name: string; location: SourceLocation }[]): void {
        for (const parameter of parameters) {
            this.context.warning(DiagnosticCodes.DialogTemplateParameterNotExported, `Parameter '${parameter.name}' is left out of the UI contract - dialog template '${template}' declares no key that receives it`, parameter.location);
        }
    }

    private validate(name: string, bindings: readonly { name: string; location: SourceLocation }[], scope: readonly string[], location: SourceLocation): void {
        const entry = this.targets.resolve(name, scope);
        if (entry === undefined) {
            this.context.warning(DiagnosticCodes.UnknownDialogScreen, `Dialog target '${name}' does not resolve to exactly one screen - name or qualify the target screen`, location);
            return;
        }
        if (entry.screen.fits?.length && !entry.screen.fits.includes('Dialog')) {
            this.context.error(DiagnosticCodes.DialogScreenNotFitted, `Screen '${name}' does not fit dialog`, location);
        }
        const groups = new Map<string, DialogKey[]>();
        for (const { name, query, scope } of this.targets.sources(entry)) {
            if (name === null) continue;
            const group = groups.get(name);
            const key = { name, query, scope };
            if (group === undefined) groups.set(name, [key]); else group.push(key);
        }
        for (const [key, sources] of groups) {
            if (sources.length < 2) continue;
            const queries = new Set(sources.flatMap(source => {
                const query = this.targets.resolveQuery(source.query, source.scope)?.node;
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

}

class Openers extends ScreenplaySyntaxWalker {
    constructor(private readonly targets: DialogTargets, private readonly scope: readonly string[], private readonly parameters = noParameters) { super(); }

    override visitNode(node: SyntaxNode): void {
        if (node.kind === 'ScreenToolbarSyntax') this.targets.toolbar(node as ScreenToolbarSyntax, this.scope);
    }

    override visitOpenDialogAction(action: OpenDialogActionSyntax): void {
        this.targets.openTemplate(action);
    }

    override visitOpenScreenDialogAction(action: OpenScreenDialogActionSyntax): void {
        if (!this.parameters.has(action.screen)) this.targets.open(action, this.scope);
    }
}
