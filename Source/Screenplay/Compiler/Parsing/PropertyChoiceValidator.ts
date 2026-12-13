// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SyntaxNode } from '../Syntax/SyntaxNode';
import { SourceLocation } from '../Diagnostics/SourceLocation';
import { CommandSyntax } from '../Syntax/Commands';
import { PropertyChoiceSyntax, ToolbarButtonSyntax, ToolbarItemSyntax } from '../Syntax/Screens';
import { AuthoringProductionResolver } from '../Syntax/AuthoringProductionResolver';
import { ApplicationSyntax, FeatureSyntax, ModuleSyntax, SliceSyntax } from '../Syntax/Structure';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

type PropertyChoiceHost = ToolbarButtonSyntax | ToolbarItemSyntax;

// Share the choice-bearing host traversal across validation, navigation and repairs.
export class PropertyChoiceWalker extends ScreenplaySyntaxWalker {
    private readonly scope: string[] = [];
    constructor(private readonly visitHost: (host: PropertyChoiceHost, scope: readonly string[]) => void) { super(); }

    override visitModule(syntax: ModuleSyntax): void { this.within(syntax.name, () => super.visitModule(syntax)); }
    override visitFeature(syntax: FeatureSyntax): void { this.within(syntax.name, () => super.visitFeature(syntax)); }
    override visitSlice(syntax: SliceSyntax): void { this.within(syntax.name, () => super.visitSlice(syntax)); }

    override visitNode(node: SyntaxNode): void {
        if (node.kind !== 'ToolbarItemSyntax' && node.kind !== 'ToolbarButtonSyntax') return;
        const host = node as PropertyChoiceHost;
        if (host.choices?.length) this.visitHost(host, this.scope);
    }

    private within(name: string, visit: () => void): void {
        this.scope.push(name);
        visit();
        this.scope.pop();
    }
}

function uniqueChoiceMatch<T>(items: readonly T[]): T | undefined {
    return items.length === 1 ? items[0] : undefined;
}

function choiceInputs(command?: CommandSyntax) {
    return command?.properties.filter(property => !property.isGenerated) ?? [];
}

function resolveChoiceCommand(declarations: RefusalDeclarations, scope: readonly string[], host: PropertyChoiceHost) {
    if (host.kind === 'ToolbarItemSyntax') return declarations.resolveInScope(host.target, scope, commands)?.node;
    return host.slice == null ? undefined : toolbarChoiceCommand(declarations.slices, host.slice);
}

export function toolbarChoiceCommand(slices: AuthoringProductionResolver['slices'], reference: string) {
    const slice = uniqueChoiceMatch(slices.filter(({ scope }) => {
        const name = scope.join('.');
        return name === reference || name.endsWith(`.${reference}`);
    }))?.slice;
    return slice?.type === 'StateChange' ? uniqueChoiceMatch(slice.commands) : undefined;
}

const commands = (slice: SliceSyntax) => slice.commands;

export function validatePropertyChoices(application: ApplicationSyntax, declarations: RefusalDeclarations, context: ParserContext): void {
    new PropertyChoiceWalker((host, scope) => {
        const item = host.kind === 'ToolbarItemSyntax';
        if (!item && host.slice == null) return;
        const name = item ? `Toolbar item '${host.name}'` : `Toolbar button '${host.id}'`;
        const command = resolveChoiceCommand(declarations, scope, host);
        const inputs = choiceInputs(command).map(property => property.name);
        for (const choice of host.choices!) {
            if (command === undefined) {
                context.error(item ? DiagnosticCodes.UnknownScreenDirective : DiagnosticCodes.InvalidToolbarButton, `${name} must invoke a single command to choose '${choice.property}'`, choice.location);
            } else if (!inputs.includes(choice.property)) {
                context.error(DiagnosticCodes.UnknownChosenInput, `${name} chooses '${choice.property}', which is not a choosable input of '${command.name}' - inputs: ${inputs.join(', ') || 'none'}`, choice.location);
            } else if (item && host.parameters.some(parameter => parameter.name === choice.property)) {
                context.error(DiagnosticCodes.ConflictingInputChoice, `${name} both chooses '${choice.property}' and binds it with 'parameter'`, choice.location);
            }
        }
    }).visitApplication(application);
}

type ChoiceMember = 'property' | 'query' | 'show';

const queries = (slice: SliceSyntax) => slice.queries;
const readModels = (slice: SliceSyntax) => slice.readModels ?? [];

/** Resolves a choice's input, query, or display field from the owning invoker, not by global name. */
export function propertyChoiceDefinition(application: ApplicationSyntax, location: SourceLocation, member: ChoiceMember) {
    const declarations = new RefusalDeclarations(application);
    const matches: { name: string; location: SourceLocation }[] = [];
    for (const { slice, scope } of declarations.slices) {
        new PropertyChoiceWalker(host => {
            const choice = host.choices?.find(choice => choice.location.line === location.line && choice.location.path === location.path);
            if (choice === undefined) return;
            const target = resolveMember(declarations, scope, host, choice, member);
            if (target !== undefined) matches.push(target);
        }).visitSlice(slice);
    }
    return uniqueChoiceMatch(matches);
}

function resolveMember(declarations: RefusalDeclarations, scope: readonly string[], host: PropertyChoiceHost, choice: PropertyChoiceSyntax, member: ChoiceMember) {
    if (member === 'property') {
        const inputs = choiceInputs(resolveChoiceCommand(declarations, scope, host));
        return uniqueChoiceMatch(inputs.filter(input => input.name === choice.property));
    }
    const query = declarations.resolveInScope(choice.query, scope, queries);
    if (member === 'query' || query === null) return query?.node;
    const view = declarations.resolve(query.node.returnType.name, query.slice, readModels);
    return uniqueChoiceMatch(view?.node.properties.filter(field => field.name === choice.show) ?? []);
}
