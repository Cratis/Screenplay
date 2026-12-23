// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Diagnostic } from '../Diagnostics/Diagnostic';
import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { CompilationResult } from '../ScreenplayCompiler';
import { ApplicationSyntax, FeatureSyntax, ModuleSyntax, SliceSyntax } from '../Syntax/Structure';
import { ScreenActionSyntax, ScreenDirectiveSyntax, ScreenGuardedActionSyntax, ScreenSyntax, ToolbarItemSyntax } from '../Syntax/Screens';
import { RefusalDeclarations } from './RefusalDeclarations';
import { ActionSubjectContext, ActionSubjectInputs } from './ActionSubjectInputs';
import { itemSubjects, unresolvedSubjectMessage, visibleWithin } from './ActionSubjectVisibility';

export interface ActionSubjectEvidence {
    readonly authored: ScreenActionSyntax | ToolbarItemSyntax;
    readonly effective: ScreenActionSyntax | ToolbarItemSyntax;
    readonly command: string;
    readonly context: ActionSubjectContext;
}

export function resolveActionSubjectApplication(application: ApplicationSyntax, observe?: (evidence: ActionSubjectEvidence) => void): CompilationResult<ApplicationSyntax> {
    const diagnostics: Diagnostic[] = [];
    const declarations = new RefusalDeclarations(application);
    const resolver = new ActionSubjectInputs(declarations, diagnostics);
    const hasSubject = (context: ActionSubjectContext, guarded: boolean): boolean => {
        if (context.data.length === 1) return true;
        const message = unresolvedSubjectMessage(context.data, guarded);
        diagnostics.push({ severity: 'warning', code: DiagnosticCodes.UnresolvedActionSubject, message, location: context.location });
        return false;
    };
    const itemContext = (authored: ScreenActionSyntax['subject'], visible: ActionSubjectContext): ActionSubjectContext => {
        const data = itemSubjects(authored, visible.data, visible.tables);
        return data === visible.data ? visible : { ...visible, data };
    };
    const toolbar = (item: ToolbarItemSyntax, visible: ActionSubjectContext): ToolbarItemSyntax => {
        if (item.syntaxKind !== 'Action') return item;
        const context = itemContext(item.subject, visible);
        const chosen = item.choices?.map(choice => choice.property) ?? [];
        const subject = resolver.subject(item.subject, item.target, [...item.parameters.map(parameter => parameter.name), ...chosen], context);
        const authored = item.parameters.map(parameter => ({ kind: 'InteractionArgumentSyntax' as const, name: parameter.name, binding: parameter.binding.path, location: parameter.location }));
        const additions = subject === 'Item' && hasSubject(context, false) ? resolver.inputs(item.target, authored, context, chosen).slice(authored.length) : [];
        const parameters = [...item.parameters, ...additions.map(input => ({ kind: 'ScreenNavigationParameterSyntax' as const, name: input.name, binding: { kind: 'UiBindingSyntax' as const, bindingKind: 'DataContext' as const, path: input.binding, query: null, componentId: null, componentPropertyPath: null, mode: null, nullBehavior: null, expectedValueType: null, literal: null, rawText: null, location: input.location }, location: input.location }))];
        const effective = subject == null && additions.length === 0 ? item : { ...item, subject, parameters };
        observe?.({ authored: item, effective, command: item.target, context });
        return effective;
    };
    const guarded = (action: ScreenGuardedActionSyntax, context: ActionSubjectContext): ScreenGuardedActionSyntax => {
        if (!hasSubject(context, true)) return action;
        if (action.subject === 'Screen' && context.data[0].type.isCollection) {
            diagnostics.push({ severity: 'warning', code: DiagnosticCodes.UnsupportedActionSubjectContext, message: "A guarded action 'for screen' cannot use a collection as 'item' - use a single-record data context or 'for item'", location: action.location });
            return action;
        }
        const fallback = action.otherwise;
        return { ...action,
            alternatives: action.alternatives.map(alternative => ({ ...alternative, arguments: resolver.inputs(alternative.command, alternative.arguments, { ...context, location: alternative.location }) })),
            otherwise: fallback !== null && fallback.command !== null ? { ...fallback, arguments: resolver.inputs(fallback.command, fallback.arguments, { ...context, location: fallback.location }) } : fallback,
        };
    };
    const plain = (node: ScreenActionSyntax, visible: ActionSubjectContext): ScreenActionSyntax => {
        const context = itemContext(node.subject, visible);
        const subject = resolver.subject(node.subject, node.command, (node.inputs ?? []).map(input => input.name), context);
        const inputs = subject === 'Item' && hasSubject(context, false) ? resolver.inputs(node.command, node.inputs ?? [], context) : node.inputs;
        const effective = subject == null && inputs === node.inputs ? node : { ...node, subject, ...(inputs === undefined ? {} : { inputs }) };
        observe?.({ authored: node, effective, command: node.command, context });
        return effective;
    };
    const body = (directives: readonly ScreenDirectiveSyntax[], inherited: ActionSubjectContext): readonly ScreenDirectiveSyntax[] => {
        const scope = visibleWithin(directives, inherited);
        return directives.map(node => {
            const context = { ...scope, location: node.location };
            switch (node.kind) {
                case 'ScreenActionSyntax': return plain(node, context);
                case 'ScreenGuardedActionSyntax': return guarded(node, context);
                case 'ScreenToolbarSyntax': return { ...node, items: node.items.map(item => toolbar(item, { ...context, location: item.location })) };
                case 'ScreenSectionSyntax': return { ...node, directives: body(node.directives, scope) };
                case 'ScreenTemplateReferenceSyntax': return { ...node, slots: node.slots.map(slot => ({ ...slot, directives: body(slot.directives, scope) })) };
                case 'ScreenComponentSyntax': return { ...node, slots: node.slots.map(slot => ({ ...slot, directives: body(slot.directives, scope) })) };
                default: return node;
            }
        });
    };
    const screen = (node: ScreenSyntax, scope: readonly string[]): ScreenSyntax => {
        const context = { data: [], tables: [], interactionData: [], scope, location: node.location };
        return { ...node, directives: body(node.directives, context), ...(node.contributions === undefined ? {} : { contributions: node.contributions.map(contribution => ({ ...contribution, directives: body(contribution.directives, context) })) }) };
    };
    const screens = (owner: ApplicationSyntax | ModuleSyntax | FeatureSyntax, scope: readonly string[]) =>
        owner.screens === undefined ? {} : { screens: owner.screens.map(node => screen(node, scope)) };
    const slice = (node: SliceSyntax): SliceSyntax => ({ ...node, screens: node.screens.map(screenNode => screen(screenNode, declarations.scopeOf(node))) });
    const feature = (node: FeatureSyntax, parent: readonly string[]): FeatureSyntax => {
        const scope = [...parent, node.name];
        return { ...node, ...screens(node, scope), features: node.features.map(child => feature(child, scope)), slices: node.slices.map(slice) };
    };
    const module = (node: ModuleSyntax): ModuleSyntax => {
        const scope = [node.name];
        return { ...node, ...screens(node, scope), features: node.features.map(child => feature(child, scope)) };
    };
    const value = { ...application, ...screens(application, []), modules: application.modules.map(module) };
    return { value, diagnostics, success: !diagnostics.some(diagnostic => diagnostic.severity === 'error') };
}
