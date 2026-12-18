// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { eventDeclarations } from '../Syntax/EventDeclarations';
import type { BehaviorSyntax, InteractionActionSyntax, UsesBehaviorSyntax } from '../Syntax/Interactions';
import type { ScreenComponentSyntax, ScreenDirectiveSyntax } from '../Syntax/Screens';
import type { ApplicationSyntax } from '../Syntax/Structure';
import type { ParserContext } from './ParserContext';
import { validateGuardedActions } from './GuardedActionValidator';
import type { RefusalDeclarations } from './RefusalDeclarations';
import { ScreenDialogTargetValidator } from './ScreenDialogTargetValidator';
import { validateStorylines } from './StorylineValidator';
import { freeScreens, reportScopedReference, scopedScreens, screenDirectives, type ScopedName } from './ScreenReferenceDeclarations';

export function validateScreenInteractions(application: ApplicationSyntax, declarations: RefusalDeclarations, context: ParserContext): void {
    validateStorylines(application, declarations.slices, context);
    new InteractionReferences(application, declarations, context).validate();
}

class InteractionReferences {
    private readonly screens: ScopedName[];
    private readonly commands: ScopedName[];
    private readonly queries: ScopedName[];
    private readonly dialogTemplates: ReadonlySet<string>;
    private readonly events: ReadonlySet<string>;
    private readonly triggers: ReadonlySet<string>;
    private readonly behaviors: ReadonlyMap<string | null, BehaviorSyntax>;
    private readonly extensions: ReadonlySet<string>;

    private readonly dialogs: ScreenDialogTargetValidator;
    private readonly slices: RefusalDeclarations['slices'];

    constructor(private readonly application: ApplicationSyntax, declarations: RefusalDeclarations, private readonly context: ParserContext) {
        const { slices } = declarations;
        this.slices = slices;
        const screens = scopedScreens(application, slices);
        this.screens = screens;
        this.dialogs = new ScreenDialogTargetValidator(screens, declarations, context);
        this.commands = slices.flatMap(({ slice, scope }) => slice.commands.map(({ name }) => ({ name, scope })));
        this.queries = slices.flatMap(({ slice, scope }) => slice.queries.map(({ name }) => ({ name, scope })));
        this.dialogTemplates = new Set(application.modules.flatMap(module => (module.dialogTemplates ?? []).map(template => template.name)));
        this.events = new Set([...slices.flatMap(({ slice }) => eventDeclarations(slice).map(event => event.name)), ...application.imports.map(item => item.qualifiedName.split('.').at(-1)!)]);
        this.triggers = new Set(application.declaredTriggers?.map(trigger => trigger.name));
        this.behaviors = new Map(application.behaviors?.map(behavior => [behavior.name, behavior]));
        this.extensions = new Set(application.systems?.filter(system => system.extension != null).map(system => system.name));
    }

    validate(): void {
        const sliceScreens = this.slices.flatMap(({ slice, scope }) => slice.screens.map(screen => ({ screen, scope })));
        for (const { screen, scope } of [...sliceScreens, ...freeScreens(this.application)]) {
            for (const directive of screenDirectives(screen.directives)) this.validateScreenCommand(directive, scope);
        }
        validateGuardedActions(this.application, this.context);
        for (const behavior of this.behaviors.values()) this.validateBehavior(behavior, []);
        for (const layout of this.application.layouts ?? []) this.validateAttachments(layout, []);
        for (const module of this.application.modules) {
            for (const template of [...(module.screenTemplates ?? []), ...(module.dialogTemplates ?? [])]) this.validateAttachments(template, [module.name]);
        }
        for (const { screen, scope } of sliceScreens) {
            for (const directive of screenDirectives(screen.directives)) this.validateDirective(directive, scope);
        }
        this.dialogs.validateFreeScreens();
    }

    private validateScreenCommand(directive: ScreenDirectiveSyntax, scope: readonly string[]): void {
        const actions = directive.kind === 'ScreenActionSyntax' ? [directive]
            : directive.kind === 'ScreenGuardedActionSyntax' ? [...directive.alternatives, directive.otherwise] : [];
        for (const action of actions) {
            if (action?.command == null) continue;
            reportScopedReference({ reference: action.command, scope, location: action.location },
                { declarations: this.commands, code: DiagnosticCodes.UnknownCommand, kind: 'command' }, this.context);
        }
    }

    private validateDirective(directive: ScreenDirectiveSyntax, scope: readonly string[]): void {
        switch (directive.kind) {
            case 'ScreenBehaviorSyntax': this.validateBehavior(directive.behavior, scope); break;
            case 'ScreenUsesBehaviorSyntax': this.validateUses(directive.uses); break;
            case 'ScreenToolbarSyntax': this.dialogs.validateToolbar(directive, scope); break;
            case 'ScreenTableSyntax': this.validateAttachments(directive, scope); break;
            case 'ScreenComponentSyntax': this.validateComponent(directive, scope); break;
        }
    }

    private validateComponent(component: ScreenComponentSyntax, scope: readonly string[]): void {
        const extensionComponent = this.isExtensionMember(component.component);
        // C# validates full interaction references on guarded component bindings only.
        for (const behavior of component.behaviors ?? []) {
            const plain = behavior.bindings.filter(binding => binding.alternatives.length === 0);
            this.dialogs.validateActions(plain.flatMap(binding => binding.actions), scope);
            this.validateBehavior({ ...behavior, bindings: behavior.bindings.filter(binding => binding.alternatives.length > 0) }, scope, extensionComponent);
        }
        for (const uses of component.usedBehaviors ?? []) {
            if (this.behaviors.get(uses.behavior)?.bindings.some(binding => binding.alternatives.length > 0)) this.validateUses(uses);
        }
    }

    private validateAttachments(owner: { behaviors?: readonly BehaviorSyntax[]; usedBehaviors?: readonly UsesBehaviorSyntax[] }, scope: readonly string[]): void {
        for (const behavior of owner.behaviors ?? []) this.validateBehavior(behavior, scope);
        for (const uses of owner.usedBehaviors ?? []) this.validateUses(uses);
    }

    private validateUses(uses: UsesBehaviorSyntax): void {
        const behavior = this.behaviors.get(uses.behavior);
        if (behavior === undefined) {
            this.context.warning(DiagnosticCodes.UnknownUsedBehavior, `Unknown behavior '${uses.behavior}' - nothing in the document declares it`, uses.location);
            return;
        }
        const declared = new Set(behavior.parameters.map(parameter => parameter.name));
        const supplied = new Set(uses.arguments.map(argument => argument.name));
        for (const argument of uses.arguments) {
            if (!declared.has(argument.name)) this.context.error(DiagnosticCodes.UnknownBehaviorArgument, `Behavior '${behavior.name}' declares no parameter '${argument.name}'`, argument.location);
        }
        for (const missing of [...declared].filter(parameter => !supplied.has(parameter)).sort()) {
            this.context.error(DiagnosticCodes.MissingBehaviorArgument, `Behavior '${behavior.name}' declares a parameter '${missing}' this attachment supplies no value for`, uses.location);
        }
    }

    private validateBehavior(behavior: BehaviorSyntax, scope: readonly string[], extensionComponent = false): void {
        const parameters = new Set(behavior.parameters.map(parameter => parameter.name));
        for (const binding of behavior.bindings) {
            const trigger = binding.trigger;
            if (trigger.kind === 'EventInteractionTriggerSyntax' && !this.events.has(trigger.eventName)) {
                this.context.warning(DiagnosticCodes.UnknownInteractionEvent, `Unknown event '${trigger.eventName}' - nothing in scope declares it`, trigger.location);
            }
            if (trigger.kind === 'ApplicationTriggerInteractionTriggerSyntax' && !this.triggers.has(trigger.triggerName) && !extensionComponent && !this.isExtensionMember(trigger.triggerName)) {
                this.context.warning(DiagnosticCodes.UnknownActionTrigger, `Unknown trigger '${trigger.triggerName}' - nothing in the document declares it, and it is not a built-in interaction kind`, trigger.location);
            }
            this.validateActions(binding.actions, scope, parameters);
            for (const alternative of binding.alternatives) this.validateActions(alternative.actions, scope, parameters);
            if (binding.otherwise !== null) this.validateActions(binding.otherwise.actions, scope, parameters);
        }
    }

    private isExtensionMember(reference: string): boolean {
        const parts = reference.split('.');
        return parts.length === 2 && this.extensions.has(parts[0]);
    }

    private validateActions(actions: readonly InteractionActionSyntax[], scope: readonly string[], parameters: ReadonlySet<string>): void {
        for (const [index, action] of actions.entries()) {
            this.validateOperand(action, scope, parameters);
            if ((action.kind === 'NavigateActionSyntax' || action.kind === 'NavigateBackActionSyntax') && index < actions.length - 1) {
                this.context.warning(DiagnosticCodes.UnreachableInteractionContinuation, 'Actions after an unconditional navigation never run - the screen they were written for is already gone', actions[index + 1].location);
            }
            this.validateActions(action.onSuccess, scope, parameters);
            this.validateActions(action.onFailure, scope, parameters);
            this.validateActions(action.onResult, scope, parameters);
        }
    }

    private validateOperand(action: InteractionActionSyntax, scope: readonly string[], parameters: ReadonlySet<string>): void {
        const location = action.location;
        switch (action.kind) {
            case 'ExecuteCommandActionSyntax':
                if (!parameters.has(action.command)) reportScopedReference({ reference: action.command, scope, location },
                    { declarations: this.commands, code: DiagnosticCodes.UnknownActionCommand, kind: 'command' }, this.context);
                break;
            case 'NavigateActionSyntax':
                if (!parameters.has(action.screen)) reportScopedReference({ reference: action.screen, scope, location },
                    { declarations: this.screens, code: DiagnosticCodes.UnknownActionScreen, kind: 'screen' }, this.context);
                break;
            case 'RefreshQueryActionSyntax':
                if (!parameters.has(action.query)) reportScopedReference({ reference: action.query, scope, location },
                    { declarations: this.queries, code: DiagnosticCodes.UnknownActionQuery, kind: 'query' }, this.context);
                break;
            case 'OpenScreenDialogActionSyntax':
                if (!parameters.has(action.screen)) this.dialogs.validateOpen(action, scope);
                break;
            case 'OpenDialogActionSyntax':
                if (!parameters.has(action.dialogTemplate) && !this.dialogTemplates.has(action.dialogTemplate)) {
                    this.context.warning(DiagnosticCodes.UnknownActionDialogTemplate, `Unknown dialog template '${action.dialogTemplate}' - no module in the document declares it`, location);
                }
                break;
            case 'RaiseTriggerActionSyntax':
                if (!parameters.has(action.trigger) && !this.triggers.has(action.trigger)) this.context.warning(DiagnosticCodes.UnknownActionTrigger, `Unknown trigger '${action.trigger}' - nothing in the document declares it`, location);
                break;
        }
    }
}
