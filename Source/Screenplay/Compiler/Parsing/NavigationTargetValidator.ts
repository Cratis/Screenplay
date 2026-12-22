// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { BehaviorSyntax, NavigateActionSyntax } from '../Syntax/Interactions';
import type { QuerySyntax } from '../Syntax/Queries';
import type { ScreenDirectiveSyntax, ScreenNavigateSyntax, ScreenSyntax, ToolbarItemSyntax } from '../Syntax/Screens';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax, SliceSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { ReadModelKeyShapes } from './ReadModelKeyShapes';
import { referenceDirectives, ScopedScreen } from './ScopedScreens';
import { ScreenTargetKeys } from './ScreenTargetKeys';
import { dialogNamedBehaviors, structuralDialogBindings } from './StructuralDialogBindings';

/** Warns when a navigation supplies parameters but none feeds a known address key of the destination. */
export function validateNavigationTargets(application: ApplicationSyntax, targets: ScreenTargetKeys, viewKeys: ReadModelKeyShapes, context: ParserContext): void {
    const validator = new NavigationTargets(targets, viewKeys, context);
    validator.visitApplication(application);
    const parsedBehaviors = new Set(application.behaviors ?? []);
    for (const behavior of dialogNamedBehaviors(application)) {
        if (!parsedBehaviors.has(behavior)) validator.visitBehavior(behavior);
    }
}

class NavigationTargets extends ScreenplaySyntaxWalker {
    private readonly keys = new Map<ScreenSyntax, readonly string[]>();
    private scope: readonly string[] = [];
    private behaviorParameters: ReadonlySet<string> = new Set();

    constructor(private readonly targets: ScreenTargetKeys, private readonly viewKeys: ReadModelKeyShapes, private readonly context: ParserContext) { super(); }

    override visitModule(syntax: ModuleSyntax): void {
        this.within([...this.scope, syntax.name], () => {
            const structural = structuralDialogBindings(syntax);
            structural.inline.forEach(behavior => this.visitBehavior(behavior));
            for (const form of structural.forms) {
                if (form.onSubmit !== undefined) this.check(form.onSubmit.screen, [form.onSubmit.by], form.onSubmit.location);
                form.behaviors.forEach(behavior => this.visitBehavior(behavior));
            }
            super.visitModule(syntax);
        });
    }

    override visitFeature(syntax: FeatureSyntax): void {
        this.within([...this.scope, syntax.name], () => {
            structuralDialogBindings(syntax).inline.forEach(behavior => this.visitBehavior(behavior));
            super.visitFeature(syntax);
        });
    }

    override visitSlice(syntax: SliceSyntax): void { this.within([...this.scope, syntax.name], () => super.visitSlice(syntax)); }

    override visitBehavior(syntax: BehaviorSyntax): void {
        const previous = this.behaviorParameters;
        this.behaviorParameters = new Set(syntax.parameters.map(parameter => parameter.name));
        super.visitBehavior(syntax);
        this.behaviorParameters = previous;
    }

    override visitNavigateAction(syntax: NavigateActionSyntax): void {
        if (!this.behaviorParameters.has(syntax.screen)) this.check(syntax.screen, (syntax.arguments ?? []).map(argument => argument.name), syntax.location);
    }

    override visitScreenDirective(syntax: ScreenDirectiveSyntax): void {
        if (syntax.kind === 'ScreenNavigateSyntax') this.navigation(syntax);
        if (syntax.kind === 'ScreenToolbarSyntax') syntax.items.forEach(item => this.toolbarItem(item));
        super.visitScreenDirective(syntax);
    }

    private navigation(syntax: ScreenNavigateSyntax): void {
        const names = syntax.parameters.map(parameter => parameter.name);
        if (syntax.by !== null) names.push(syntax.by);
        this.check(syntax.screen, names, syntax.location);
    }

    private toolbarItem(syntax: ToolbarItemSyntax): void {
        if (syntax.syntaxKind === 'Navigate') this.check(syntax.target, syntax.parameters.map(parameter => parameter.name), syntax.location);
    }

    private within(scope: readonly string[], visit: () => void): void {
        const previous = this.scope;
        this.scope = scope;
        visit();
        this.scope = previous;
    }

    private check(name: string, names: readonly string[], location: SourceLocation): void {
        if (names.length === 0) return;
        const target = this.targets.resolve(name, this.scope);
        if (target === undefined) return;
        let keys = this.keys.get(target.screen);
        if (keys === undefined) {
            keys = this.addressKeys(target);
            this.keys.set(target.screen, keys);
        }
        if (keys.length === 0 || keys.some(key => names.includes(key))) return;
        this.context.warning(DiagnosticCodes.NavigationParameterMissesScreenKey, `Navigation to '${name}' supplies ${quote(orderedNames(names))}, but the target screen is keyed by ${quote(keys)}`, location);
    }

    private addressKeys(target: ScopedScreen): readonly string[] {
        const directives = [...referenceDirectives(target.screen.directives)];
        if (directives.some(directive => directive.kind === 'ScreenTemplateReferenceSyntax' || directive.kind === 'ScreenComponentSyntax')) return [];

        const sources = [...this.targets.sources(target)];
        if (!hasUniqueProvisions(directives, sources)) return [];

        const keys: string[] = [];
        for (const source of sources) {
            const query = this.targets.resolveQuery(source.query, source.scope);
            if (query === null || this.hasNonAddressKey(query.node, query.scope)) return [];
            if (source.name !== null) keys.push(source.name);
            else if (query.node.by !== null || query.node.filters.length > 0) return [];
        }
        return orderedNames(keys);
    }

    private hasNonAddressKey(query: QuerySyntax, scope: readonly string[]): boolean {
        return query.by?.source != null || (query.byParts?.length ?? 0) > 0 ||
            (!query.returnType.isCollection && this.viewKeys.viewKey(query.returnType.name, scope).length > 1);
    }
}

function hasUniqueProvisions(directives: readonly ScreenDirectiveSyntax[], sources: readonly { need: string | null }[]): boolean {
    return directives.every(directive => directive.kind !== 'ScreenNeedSyntax' ||
        sources.filter(source => source.need === (directive.alias ?? directive.type.name)).length === 1);
}

function orderedNames(names: readonly string[]): string[] { return [...new Set(names)].sort(); }

function quote(names: readonly string[]): string { return names.map(name => `'${name}'`).join(', '); }
