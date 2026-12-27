// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { nameSuggestionSuffix } from '../Diagnostics/NameSuggestions';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import type { BehaviorSyntax, InteractionActionSyntax, InteractionBindingSyntax, InteractionTriggerSyntax, UsesBehaviorSyntax } from '../Syntax/Interactions';
import type { ScreenComponentSyntax, ScreenDirectiveSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import { ParserContext } from './ParserContext';
import type { RefusalDeclarations } from './RefusalDeclarations';
import type { ScopedScreen } from './ScopedScreens';
import { namedInteractionBehaviors, structuralInteractionAttachments } from './StructuralInteractionAttachments';

type Scope = readonly string[];
type ReferenceKind = 'command' | 'screen' | 'query';
type Declaration = { readonly name: string; readonly scope: Scope };
const unknownReferenceCodes = {
    command: DiagnosticCodes.UnknownActionCommand,
    screen: DiagnosticCodes.UnknownActionScreen,
    query: DiagnosticCodes.UnknownActionQuery,
};

export function validateInteractionReferences(application: ApplicationSyntax, slices: RefusalDeclarations['slices'], context: ParserContext): void {
    new InteractionReferenceValidator(application, slices, context).validate();
}

export function validateScreenCommandReferences(screens: readonly ScopedScreen[], slices: RefusalDeclarations['slices'], context: ParserContext): void {
    const commands = commandIndex(slices);
    const report = (name: string, location: SourceLocation, scope: Scope): void => {
        const matches = matchingScopes(name, scope, commands);
        if (matches.length === 0) {
            context.warning(DiagnosticCodes.UnknownCommand, `Unknown command '${name}' - nothing in scope declares it${nameSuggestionSuffix(name, commands.keys())}`, location);
        }
        reportAmbiguity('command', name, location, matches, context);
    };
    for (const { screen, scope } of [...screens.filter(entry => entry.inSlice), ...screens.filter(entry => !entry.inSlice)]) {
        for (const directive of screenReferenceDirectives(screen.directives)) {
            if (directive.kind === 'ScreenActionSyntax') report(directive.command, directive.location, scope);
            if (directive.kind !== 'ScreenGuardedActionSyntax') continue;
            for (const alternative of directive.alternatives) report(alternative.command, alternative.location, scope);
            if (directive.otherwise?.command != null) report(directive.otherwise.command, directive.otherwise.location, scope);
        }
    }
}

function* screenReferenceDirectives(directives: readonly ScreenDirectiveSyntax[]): Generator<ScreenDirectiveSyntax> {
    for (const directive of directives) {
        yield directive;
        if (directive.kind === 'ScreenSectionSyntax' || directive.kind === 'ScreenSlotSyntax') yield* screenReferenceDirectives(directive.directives);
        if (directive.kind === 'ScreenTemplateReferenceSyntax') yield* screenReferenceDirectives(directive.slots);
    }
}

function commandIndex(slices: RefusalDeclarations['slices']): ReadonlyMap<string, Scope[]> {
    return index(slices.flatMap(({ slice, scope }) => slice.commands.map(({ name }) => ({ name, scope }))));
}

function reportAmbiguity(kind: ReferenceKind, name: string, location: SourceLocation, matches: readonly Scope[], context: ParserContext): void {
    if (matches.length < 2) return;
    const where = matches.map(match => match.join('.')).join(', ');
    context.warning(DiagnosticCodes.AmbiguousReference, `Ambiguous ${kind} '${name}' - it matches ${matches.length} declarations equally well (${where}); qualify it to say which`, location);
}

function* featuresIn(features: readonly FeatureSyntax[], parent: Scope): Generator<{ feature: FeatureSyntax; scope: Scope }> {
    for (const feature of features) {
        const scope = [...parent, feature.name];
        yield { feature, scope };
        yield* featuresIn(feature.features, scope);
    }
}

function* screenDeclarations(application: ApplicationSyntax, slices: RefusalDeclarations['slices']): Generator<Declaration> {
    for (const { name } of application.screens ?? []) yield { name, scope: [] };
    for (const module of application.modules) {
        const moduleScope = [module.name];
        for (const { name } of module.screens ?? []) yield { name, scope: moduleScope };
        for (const { feature, scope } of featuresIn(module.features, moduleScope)) {
            for (const { name } of feature.screens ?? []) yield { name, scope };
        }
    }
    for (const { slice, scope } of slices) {
        for (const { name } of slice.screens) yield { name, scope };
    }
}

function index(declarations: Iterable<Declaration>): ReadonlyMap<string, Scope[]> {
    const byName = new Map<string, Scope[]>();
    for (const { name, scope } of declarations) {
        if (!byName.has(name)) byName.set(name, []);
        byName.get(name)!.push(scope);
    }
    return byName;
}

// Qualified names match a suffix. Bare names take all matches from the nearest enclosing scope.
function matchingScopes(reference: string, from: Scope, byName: ReadonlyMap<string, Scope[]>): readonly Scope[] {
    const parts = reference.split('.').filter(Boolean);
    const name = parts.pop();
    const named = name === undefined ? [] : byName.get(name) ?? [];
    if (parts.length > 0) return named.filter(scope => parts.length <= scope.length && parts.every((part, index) => part === scope[scope.length - parts.length + index]));
    for (let depth = from.length; depth > 0; depth--) {
        const prefix = from.slice(0, depth);
        const visible = named.filter(scope => prefix.every((part, index) => part === scope[index]));
        if (visible.length > 0) return visible;
    }
    return named;
}

class InteractionReferenceValidator {
    readonly #behaviors: ReadonlyMap<string | null, BehaviorSyntax>;
    readonly #declarations: Record<ReferenceKind, ReadonlyMap<string, Scope[]>>;
    readonly #events: ReadonlySet<string>;
    readonly #dialogs: ReadonlySet<string>;
    readonly #triggers: ReadonlySet<string>;
    readonly #extensionSystems: ReadonlySet<string>;

    constructor(readonly application: ApplicationSyntax, readonly slices: RefusalDeclarations['slices'], readonly context: ParserContext) {
        this.#behaviors = new Map(namedInteractionBehaviors(application).map(behavior => [behavior.name, behavior]));
        this.#declarations = {
            command: commandIndex(slices),
            screen: index(screenDeclarations(application, slices)),
            query: index(slices.flatMap(({ slice, scope }) => slice.queries.map(({ name }) => ({ name, scope })))),
        };
        this.#events = new Set([...slices.flatMap(({ slice }) => eventDeclarations(slice).map(event => event.name)), ...application.imports.map(imported => imported.qualifiedName.split('.').at(-1)!)]);
        this.#dialogs = new Set(application.modules.flatMap(module => module.dialogTemplates ?? []).map(template => template.name));
        this.#triggers = new Set(application.declaredTriggers?.map(trigger => trigger.name));
        this.#extensionSystems = new Set(application.systems?.filter(system => system.extension != null).map(system => system.name));
    }

    validate(): void {
        for (const behavior of namedInteractionBehaviors(this.application)) this.behavior(behavior, []);
        for (const layout of this.application.layouts ?? []) this.attachments(layout.behaviors, layout.usedBehaviors, []);
        for (const module of this.application.modules) this.moduleAttachments(module);
        // Free screens participate in lookup, but the native validator only visits interactions on slice screens.
        for (const { slice, scope } of this.slices) {
            for (const screen of slice.screens) this.directives(screen.directives, scope);
        }
    }

    private moduleAttachments(module: ModuleSyntax): void {
        const moduleScope = [module.name];
        const { direct, forms } = structuralInteractionAttachments(module);
        this.structural(direct, moduleScope);
        for (const template of [...(module.screenTemplates ?? []), ...(module.dialogTemplates ?? [])]) this.attachments(template.behaviors, template.usedBehaviors, moduleScope);
        for (const form of forms) this.structural(form.attachments, moduleScope);
        for (const { feature, scope } of featuresIn(module.features, moduleScope)) this.structural(structuralInteractionAttachments(feature).direct, scope);
    }

    private structural(attachments: ReturnType<typeof structuralInteractionAttachments>['direct'], scope: Scope): void {
        this.attachments(attachments.filter(attachment => attachment.kind === 'BehaviorSyntax'), attachments.filter(attachment => attachment.kind === 'UsesBehaviorSyntax'), scope);
    }

    private attachments(behaviors: readonly BehaviorSyntax[] = [], used: readonly UsesBehaviorSyntax[] = [], scope: Scope): void {
        for (const behavior of behaviors) this.behavior(behavior, scope);
        for (const uses of used) this.uses(uses);
    }

    private directives(directives: readonly ScreenDirectiveSyntax[], scope: Scope): void {
        for (const directive of directives) {
            switch (directive.kind) {
                case 'ScreenBehaviorSyntax': this.behavior(directive.behavior, scope); break;
                case 'ScreenUsesBehaviorSyntax': this.uses(directive.uses); break;
                case 'ScreenTableSyntax': this.attachments(directive.behaviors, directive.usedBehaviors, scope); break;
                case 'ScreenComponentSyntax': this.component(directive, scope); break;
                case 'ScreenSectionSyntax': this.directives(directive.directives, scope); break;
                case 'ScreenTemplateReferenceSyntax':
                    for (const slot of directive.slots) this.directives(slot.directives, scope);
                    break;
            }
        }
    }

    private component(component: ScreenComponentSyntax, scope: Scope): void {
        // Plain component bindings participate only in screen-dialog validation, not in these checks.
        const extension = this.fromExtension(component.component);
        for (const behavior of component.behaviors ?? []) this.behavior(behavior, scope, true, extension);
        for (const uses of component.usedBehaviors ?? []) {
            if (this.#behaviors.get(uses.behavior)?.bindings.some(binding => binding.alternatives.length > 0)) this.uses(uses);
        }
    }

    private uses(uses: UsesBehaviorSyntax): void {
        const behavior = this.#behaviors.get(uses.behavior);
        if (behavior === undefined) {
            this.context.warning(DiagnosticCodes.UnknownUsedBehavior, `Unknown behavior '${uses.behavior}' - nothing in the document declares it`, uses.location);
            return;
        }
        const declared = new Set(behavior.parameters.map(parameter => parameter.name));
        const supplied = new Set<string>();
        for (const argument of uses.arguments) {
            supplied.add(argument.name);
            if (!declared.has(argument.name)) this.context.error(DiagnosticCodes.UnknownBehaviorArgument, `Behavior '${behavior.name}' declares no parameter '${argument.name}'`, argument.location);
        }
        for (const missing of [...declared].filter(parameter => !supplied.has(parameter)).sort()) {
            this.context.error(DiagnosticCodes.MissingBehaviorArgument, `Behavior '${behavior.name}' declares a parameter '${missing}' this attachment supplies no value for`, uses.location);
        }
    }

    private behavior(behavior: BehaviorSyntax, scope: Scope, guardedOnly = false, extension = false): void {
        const parameters = new Set(behavior.parameters.map(parameter => parameter.name));
        for (const binding of behavior.bindings) {
            if (!guardedOnly || binding.alternatives.length > 0) this.binding(binding, scope, parameters, extension);
        }
    }

    private binding(binding: InteractionBindingSyntax, scope: Scope, parameters: ReadonlySet<string>, extension: boolean): void {
        this.trigger(binding.trigger, extension);
        this.actions(binding.actions, scope, parameters);
        for (const alternative of binding.alternatives) this.actions(alternative.actions, scope, parameters);
        if (binding.otherwise !== null) this.actions(binding.otherwise.actions, scope, parameters);
    }

    private trigger(trigger: InteractionTriggerSyntax, extension: boolean): void {
        if (trigger.kind === 'EventInteractionTriggerSyntax' && !this.#events.has(trigger.eventName)) {
            this.context.warning(DiagnosticCodes.UnknownInteractionEvent, `Unknown event '${trigger.eventName}' - nothing in scope declares it`, trigger.location);
        }
        if (trigger.kind === 'ApplicationTriggerInteractionTriggerSyntax' && !this.isKnownTrigger(trigger.triggerName, extension)) {
            this.context.warning(DiagnosticCodes.UnknownActionTrigger, `Unknown trigger '${trigger.triggerName}' - nothing in the document declares it, and it is not a built-in interaction kind`, trigger.location);
        }
    }

    private isKnownTrigger(name: string, extension: boolean): boolean {
        return this.#triggers.has(name) || extension || this.fromExtension(name);
    }

    private fromExtension(name: string): boolean {
        const parts = name.split('.');
        return parts.length === 2 && this.#extensionSystems.has(parts[0]);
    }

    private actions(actions: readonly InteractionActionSyntax[], scope: Scope, parameters: ReadonlySet<string>): void {
        actions.forEach((action, index) => {
            this.operand(action, scope, parameters);
            if ((action.kind === 'NavigateActionSyntax' || action.kind === 'NavigateBackActionSyntax') && index + 1 < actions.length) {
                this.context.warning(DiagnosticCodes.UnreachableInteractionContinuation,
                    'Actions after an unconditional navigation never run - the screen they were written for is already gone', actions[index + 1].location);
            }
            this.actions(action.onSuccess, scope, parameters);
            this.actions(action.onFailure, scope, parameters);
            this.actions(action.onResult, scope, parameters);
        });
    }

    private operand(action: InteractionActionSyntax, scope: Scope, parameters: ReadonlySet<string>): void {
        switch (action.kind) {
            case 'ExecuteCommandActionSyntax': this.reference('command', action.command, action.location, scope, parameters); break;
            case 'NavigateActionSyntax': this.reference('screen', action.screen, action.location, scope, parameters); break;
            case 'RefreshQueryActionSyntax': this.reference('query', action.query, action.location, scope, parameters); break;
            case 'OpenDialogActionSyntax':
                if (!parameters.has(action.dialogTemplate) && !this.#dialogs.has(action.dialogTemplate)) {
                    this.context.warning(DiagnosticCodes.UnknownActionDialogTemplate, `Unknown dialog template '${action.dialogTemplate}' - no module in the document declares it`, action.location);
                }
                break;
            case 'RaiseTriggerActionSyntax':
                if (!parameters.has(action.trigger) && !this.#triggers.has(action.trigger)) {
                    this.context.warning(DiagnosticCodes.UnknownActionTrigger, `Unknown trigger '${action.trigger}' - nothing in the document declares it`, action.location);
                }
                break;
        }
    }

    private reference(kind: ReferenceKind, name: string, location: SourceLocation, scope: Scope, parameters: ReadonlySet<string>): void {
        if (parameters.has(name)) return;
        const matches = matchingScopes(name, scope, this.#declarations[kind]);
        if (matches.length === 0) this.context.warning(unknownReferenceCodes[kind], `Unknown ${kind} '${name}' - nothing in scope declares it`, location);
        reportAmbiguity(kind, name, location, matches, this.context);
    }
}
