// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import { SyntaxNode } from '../Syntax/SyntaxNode';
import { CommandSyntax } from '../Syntax/Commands';
import { PropertyChoiceSyntax, ScreenNavigationParameterSyntax, ToolbarButtonSyntax, ToolbarItemSyntax } from '../Syntax/Screens';
import { ApplicationSyntax, FeatureSyntax, ModuleSyntax, SliceSyntax } from '../Syntax/Structure';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import { ParserContext } from './ParserContext';
import { RefusalDeclarations } from './RefusalDeclarations';

export function validatePropertyChoices(application: ApplicationSyntax, declarations: RefusalDeclarations, context: ParserContext): void {
    new PropertyChoiceValidator(declarations, context).visitApplication(application);
}

class PropertyChoiceValidator extends ScreenplaySyntaxWalker {
    private readonly scope: string[] = [];

    constructor(private readonly declarations: RefusalDeclarations, private readonly context: ParserContext) { super(); }

    override visitModule(syntax: ModuleSyntax): void { this.within(syntax.name, () => super.visitModule(syntax)); }
    override visitFeature(syntax: FeatureSyntax): void { this.within(syntax.name, () => super.visitFeature(syntax)); }
    override visitSlice(syntax: SliceSyntax): void { this.within(syntax.name, () => super.visitSlice(syntax)); }

    override visitNode(syntax: SyntaxNode): void {
        if (syntax.kind === 'ToolbarItemSyntax') this.checkItem(syntax as ToolbarItemSyntax);
        if (syntax.kind === 'ToolbarButtonSyntax') this.checkButton(syntax as ToolbarButtonSyntax);
    }

    private within(name: string, visit: () => void): void {
        this.scope.push(name);
        visit();
        this.scope.pop();
    }

    private checkItem(item: ToolbarItemSyntax): void {
        if (!item.choices?.length) return;
        const command = this.declarations.resolveInScope(item.target, this.scope, slice => slice.commands)?.node;
        this.check(item.choices, item.parameters, command, { name: `Toolbar item '${item.name}'`, code: DiagnosticCodes.UnknownScreenDirective });
    }

    private checkButton(button: ToolbarButtonSyntax): void {
        if (!button.choices?.length || button.slice == null) return;
        const slice = this.buttonSlice(button.slice);
        const command = slice?.type === 'StateChange' && slice.commands.length === 1 ? slice.commands[0] : undefined;
        this.check(button.choices, [], command, { name: `Toolbar button '${button.id}'`, code: DiagnosticCodes.InvalidToolbarButton });
    }

    private buttonSlice(reference: string): SliceSyntax | undefined {
        const length = reference.split('.').length;
        const slices = this.declarations.slices.filter(entry => entry.scope.length >= length && entry.scope.slice(-length).join('.') === reference);
        return slices.length === 1 ? slices[0].slice : undefined;
    }

    private check(choices: readonly PropertyChoiceSyntax[], parameters: readonly ScreenNavigationParameterSyntax[], command: CommandSyntax | undefined, host: { name: string; code: string }): void {
        const inputs = command?.properties.filter(property => !property.isGenerated).map(property => property.name);
        for (const choice of choices) {
            if (inputs === undefined) {
                this.context.error(host.code, `${host.name} must invoke a single command to choose '${choice.property}'`, choice.location);
            } else if (!inputs.includes(choice.property)) {
                this.context.error(DiagnosticCodes.UnknownChosenInput, `${host.name} chooses '${choice.property}', which is not a choosable input of '${command!.name}' - inputs: ${inputs.join(', ') || 'none'}`, choice.location);
            } else if (parameters.some(parameter => parameter.name === choice.property)) {
                this.context.error(DiagnosticCodes.ConflictingInputChoice, `${host.name} both chooses '${choice.property}' and binds it with 'parameter'`, choice.location);
            }
        }
    }
}
