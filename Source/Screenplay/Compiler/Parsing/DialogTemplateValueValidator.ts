// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { DiagnosticCodes } from '../Diagnostics/DiagnosticCodes';
import type { SourceLocation } from '../Diagnostics/SourceLocation';
import type { OpenDialogActionSyntax } from '../Syntax/Interactions';
import type { ScreenToolbarSyntax } from '../Syntax/Screens';
import { ScreenplaySyntaxWalker } from '../Syntax/ScreenplaySyntaxWalker';
import type { ApplicationSyntax, FeatureSyntax, ModuleSyntax } from '../Syntax/Structure';
import type { SyntaxNode } from '../Syntax/SyntaxNode';
import type { ParserContext } from './ParserContext';
import { dialogNamedBehaviors, structuralDialogBindings } from './StructuralDialogBindings';

interface PassedValue {
    readonly template: string;
    readonly name: string;
    readonly location: SourceLocation;
}

/**
 * Warns about every value an action or a toolbar item passes to a dialog template, which declares no key that receives it.
 * It walks the authored tree rather than the places interactions are resolved from, so an opener is reported once
 * wherever it is nested, and a shared behavior is reported where it is declared rather than for each `uses`.
 */
export function validateDialogTemplateValues(application: ApplicationSyntax, context: ParserContext): void {
    const collector = new PassedValues();
    collector.visitApplication(application);
    dialogNamedBehaviors(application).forEach(behavior => collector.visitBehavior(behavior));
    for (const { template, name, location } of [...collector.values.values()].sort((left, right) => compare(left.location, right.location))) {
        context.warning(DiagnosticCodes.DialogTemplateParameterNotExported, `Parameter '${name}' is left out of the UI contract - dialog template '${template}' declares no key that receives it`, location);
    }
}

class PassedValues extends ScreenplaySyntaxWalker {
    // Keyed by location, because a behavior can be reached both from the tree and from its structural binding.
    readonly values = new Map<string, PassedValue>();

    override visitModule(syntax: ModuleSyntax): void {
        const structural = structuralDialogBindings(syntax);
        structural.inline.forEach(behavior => this.visitBehavior(behavior));
        structural.forms.forEach(form => form.behaviors.forEach(behavior => this.visitBehavior(behavior)));
        super.visitModule(syntax);
    }

    override visitFeature(syntax: FeatureSyntax): void {
        structuralDialogBindings(syntax).inline.forEach(behavior => this.visitBehavior(behavior));
        super.visitFeature(syntax);
    }

    override visitNode(node: SyntaxNode): void {
        if (node.kind !== 'ScreenToolbarSyntax') return;
        for (const item of (node as ScreenToolbarSyntax).items) {
            if (item.syntaxKind === 'Dialog') this.add(item.target, item.parameters);
        }
    }

    override visitOpenDialogAction(syntax: OpenDialogActionSyntax): void {
        this.add(syntax.dialogTemplate, syntax.arguments);
        super.visitOpenDialogAction(syntax);
    }

    private add(template: string, passed: readonly { name: string; location: SourceLocation }[]): void {
        for (const { name, location } of passed) this.values.set(`${location.line}:${location.column}:${location.path ?? ''}`, { template, name, location });
    }
}

function compare(left: SourceLocation, right: SourceLocation): number {
    const [leftPath, rightPath] = [left.path ?? '', right.path ?? ''];
    if (leftPath !== rightPath) return leftPath < rightPath ? -1 : 1;
    return left.line - right.line || left.column - right.column;
}
