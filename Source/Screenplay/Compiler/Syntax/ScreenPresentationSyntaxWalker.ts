// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { CommandFormLayoutSyntax } from './CommandFormLayoutSyntax';
import type { FormSyntax } from './DependencySources';
import type { ArrangementContainerSyntax, ArrangementNodeSyntax, ArrangementOverrideSyntax, ArrangementSlotSyntax, ArrangementSyntax, ContributionSyntax, DialogTemplateSyntax, LayoutSyntax, PlaceSyntax, ScreenTemplateSyntax, SlotSyntax, TemplateSlotContentSyntax, VariantSyntax } from './Layouts';
import type { NavigationItemSyntax, OutletItemSyntax, OutletSyntax } from './Outlets';
import { ReadSideSyntaxWalker } from './ReadSideSyntaxWalker';
import type { ComponentExposedValueSyntax, ComponentPropertySyntax, ComponentSlotSyntax, InteractionArgumentSyntax, ScreenActionAlternativeSyntax, ScreenActionOtherwiseSyntax, ScreenActionSyntax, ScreenComponentSyntax, ScreenDataSyntax, ScreenDirectiveSyntax, ScreenGuardedActionSyntax, ScreenNavigateSyntax, ScreenSyntax, ScreenTemplateReferenceSyntax, ScreenTitleSyntax, ScreenToolbarSyntax, ToolbarButtonSyntax, ToolbarItemSyntax } from './Screens';

/** Walks screens, forms, and navigation. */
export abstract class ScreenPresentationSyntaxWalker extends ReadSideSyntaxWalker {
    visitForm(syntax: FormSyntax): void {
        this.visitNode(syntax);
        if (syntax.populate !== null) this.visitNode(syntax.populate);
        syntax.fields.forEach(node => this.visitNode(node));
        syntax.columns?.forEach(node => this.visitNode(node));
        if (syntax.layout != null) this.walkFormLayout(syntax.layout);
        if (syntax.onSubmit !== null) this.visitScreenDirective(syntax.onSubmit);
    }

    private walkFormLayout(syntax: CommandFormLayoutSyntax): void {
        this.visitNode(syntax);
        syntax.columns.forEach(column => this.walkFormColumn(column));
        if (syntax.columnGap !== null) this.visitNode(syntax.columnGap);
        if (syntax.rowGap !== null) this.visitNode(syntax.rowGap);
        syntax.placements.forEach(placement => {
            this.visitNode(placement);
            if (placement.width !== null) this.visitNode(placement.width);
        });
    }

    private walkFormColumn(syntax: CommandFormLayoutSyntax['columns'][number]): void {
        this.visitNode(syntax);
        if (syntax.width !== null) this.visitNode(syntax.width);
        if (syntax.minWidth !== null) this.visitNode(syntax.minWidth);
        if (syntax.maxWidth !== null) this.visitNode(syntax.maxWidth);
    }

    visitScreen(syntax: ScreenSyntax): void {
        this.visitNode(syntax);
        syntax.available?.forEach(node => this.visitAvailable(node));
        syntax.visuals?.forEach(visual => {
            this.visitNode(visual);
            this.visitFileReference(visual.file);
        });
        syntax.directives.forEach(node => this.visitScreenDirective(node));
        syntax.contributions?.forEach(contribution => {
            this.visitNode(contribution);
            contribution.directives.forEach(node => this.visitScreenDirective(node));
        });
        syntax.outlets?.forEach(node => this.visitOutlet(node));
    }

    visitLayout(syntax: LayoutSyntax): void { this.visitLayoutMembers(syntax); }

    visitScreenTemplate(syntax: ScreenTemplateSyntax): void { this.visitLayoutMembers(syntax); }

    visitDialogTemplate(syntax: DialogTemplateSyntax): void { this.visitLayoutMembers(syntax); }

    private visitLayoutMembers(syntax: LayoutSyntax | ScreenTemplateSyntax | DialogTemplateSyntax): void {
        this.visitNode(syntax);
        syntax.slots.forEach(node => this.visitSlot(node));
        if (syntax.arrangement != null) this.visitArrangement(syntax.arrangement);
        this.visitAttachments(syntax.behaviors, syntax.usedBehaviors);
        if ('content' in syntax) syntax.content?.forEach(node => this.visitTemplateSlotContent(node));
        syntax.outlets?.forEach(node => this.visitOutlet(node));
    }

    visitSlot(syntax: SlotSyntax): void { this.visitNode(syntax); }

    visitTemplateSlotContent(syntax: TemplateSlotContentSyntax): void {
        this.visitNode(syntax);
        syntax.directives.forEach(node => this.visitScreenDirective(node));
    }

    visitArrangement(syntax: ArrangementSyntax): void {
        this.visitNode(syntax);
        if (syntax.root != null) this.visitArrangementNode(syntax.root);
        syntax.overrides?.forEach(node => this.visitArrangementOverride(node));
        syntax.variants?.forEach(node => this.visitVariant(node));
    }

    visitArrangementNode(syntax: ArrangementNodeSyntax): void {
        if (syntax.kind === 'ArrangementContainerSyntax') this.visitArrangementContainer(syntax);
        else this.visitArrangementSlot(syntax);
    }

    visitArrangementContainer(syntax: ArrangementContainerSyntax): void {
        this.visitNode(syntax);
        syntax.children.forEach(node => this.visitArrangementNode(node));
    }

    visitArrangementSlot(syntax: ArrangementSlotSyntax): void { this.visitNode(syntax); }

    visitArrangementOverride(syntax: ArrangementOverrideSyntax): void {
        this.visitNode(syntax);
        this.visitArrangementNode(syntax.root);
    }

    visitVariant(syntax: VariantSyntax): void {
        this.visitNode(syntax);
        syntax.places.forEach(node => this.visitPlace(node));
    }

    visitPlace(syntax: PlaceSyntax): void { this.visitNode(syntax); }

    visitContribution(syntax: ContributionSyntax): void {
        this.visitNode(syntax);
        if (syntax.destination != null) this.visitNode(syntax.destination);
        if (syntax.navigate != null) this.visitScreenDirective(syntax.navigate);
        syntax.items.forEach(node => this.visitOutletItem(node));
    }

    visitOutlet(syntax: OutletSyntax): void {
        this.visitNode(syntax);
        if (syntax.logo != null) this.visitNode(syntax.logo);
        syntax.items.forEach(item => this.visitOutletItem(item));
        syntax.hides?.forEach(node => this.visitNode(node));
    }

    visitOutletItem(syntax: OutletItemSyntax): void {
        this.visitNode(syntax);
        switch (syntax.kind) {
            case 'ToolbarButtonSyntax':
                syntax.choices?.forEach(node => this.visitNode(node));
                if (syntax.authorize) this.visitAuthorize(syntax.authorize);
                if (syntax.enabledWhen) this.visitCondition(syntax.enabledWhen);
                break;
            case 'OutletGroupSyntax': syntax.buttons.forEach(button => this.visitOutletItem(button)); break;
            case 'NavigationItemSyntax': this.walkNavigationItem(syntax); break;
        }
        if (syntax.position) this.visitNode(syntax.position);
    }

    private walkNavigationItem(syntax: NavigationItemSyntax): void {
        if (syntax.target) this.visitNode(syntax.target);
        syntax.children?.forEach(child => this.visitOutletItem(child));
    }

    visitScreenAction(syntax: ScreenActionSyntax): void {
        syntax.available?.forEach(node => this.visitAvailable(node));
        syntax.inputs?.forEach(input => this.visitInteractionArgument(input));
        syntax.presentation?.forEach(value => this.visitNode(value));
        if (syntax.navigate !== null) this.visitScreenDirective(syntax.navigate);
    }

    visitScreenDirective(syntax: ScreenDirectiveSyntax): void {
        if (this.visitInteractionDirective(syntax)) return;
        if (syntax.kind === 'ScreenGuardedActionSyntax') {
            this.visitScreenGuardedAction(syntax);
            return;
        }
        this.visitNode(syntax);
        this.walkScreenDirectiveChildren(syntax);
    }

    private walkScreenDirectiveChildren(syntax: ScreenDirectiveSyntax): void {
        switch (syntax.kind) {
            case 'ScreenDataSyntax': this.walkScreenData(syntax); break;
            case 'ScreenNeedSyntax':
                this.visitTypeRef(syntax.type);
                break;
            case 'ScreenActionSyntax':
                this.visitScreenAction(syntax);
                break;
            case 'ScreenNavigateSyntax':
                this.visitScreenNavigationParameters(syntax);
                break;
            case 'ScreenTemplateReferenceSyntax':
                this.visitScreenTemplateReferenceSlots(syntax);
                break;
            case 'ScreenTitleSyntax':
                this.walkScreenTitle(syntax);
                break;
            case 'ScreenSectionSyntax':
                syntax.directives.forEach(node => this.visitScreenDirective(node));
                break;
            case 'ScreenSummarySyntax':
                syntax.fields.forEach(node => this.visitNode(node));
                break;
            case 'ScreenToolbarSyntax':
                this.visitScreenToolbarChildren(syntax);
                break;
            case 'ScreenCodeSyntax':
                this.visitNode(syntax.code);
                break;
        }
    }

    private walkScreenData(syntax: ScreenDataSyntax): void {
        syntax.available?.forEach(node => this.visitAvailable(node));
        syntax.filters?.forEach(filter => {
            this.visitNode(filter);
            this.visitExpression(filter.value);
        });
        this.visitTypeRef(syntax.type);
    }

    private walkScreenTitle(syntax: ScreenTitleSyntax): void {
        if (syntax.binding != null) this.visitNode(syntax.binding);
    }

    private visitScreenNavigationParameters(syntax: ScreenNavigateSyntax): void {
        syntax.parameters.forEach(parameter => {
            this.visitNode(parameter);
            this.visitUiBinding(parameter.binding);
        });
    }

    private visitScreenTemplateReferenceSlots(syntax: ScreenTemplateReferenceSyntax): void {
        syntax.slots.forEach(slot => {
            this.visitNode(slot);
            slot.directives.forEach(node => this.visitScreenDirective(node));
        });
    }

    protected visitScreenComponentChildren(syntax: ScreenComponentSyntax): void {
        if (syntax.context !== null) this.visitUiBinding(syntax.context);
        syntax.properties.forEach(property => this.visitComponentProperty(property));
        syntax.exposes.forEach(exposed => this.visitComponentExposedValue(exposed));
        syntax.presentation.forEach(node => this.visitNode(node));
        syntax.slots.forEach(slot => this.visitComponentSlot(slot));
    }

    private visitComponentProperty(syntax: ComponentPropertySyntax): void {
        this.visitNode(syntax);
        if (syntax.binding !== null) this.visitUiBinding(syntax.binding);
        if (syntax.value !== null) this.visitExpression(syntax.value);
    }

    private visitComponentExposedValue(syntax: ComponentExposedValueSyntax): void {
        this.visitNode(syntax);
        this.visitUiBinding(syntax.binding);
    }

    private visitComponentSlot(syntax: ComponentSlotSyntax): void {
        this.visitNode(syntax);
        syntax.directives.forEach(node => this.visitScreenDirective(node));
    }

    private visitScreenToolbarChildren(syntax: ScreenToolbarSyntax): void {
        syntax.items.forEach(item => this.visitToolbarItem(item));
        (syntax.buttons ?? []).forEach(button => this.visitToolbarButton(button));
    }

    private visitToolbarItem(syntax: ToolbarItemSyntax): void {
        this.visitNode(syntax);
        syntax.parameters.forEach(parameter => {
            this.visitNode(parameter);
            this.visitUiBinding(parameter.binding);
        });
        syntax.presentation.forEach(node => this.visitNode(node));
        syntax.choices?.forEach(node => this.visitNode(node));
        if (syntax.enabledWhen) this.visitCondition(syntax.enabledWhen);
    }

    private visitToolbarButton(syntax: ToolbarButtonSyntax): void {
        this.visitNode(syntax);
        syntax.choices?.forEach(node => this.visitNode(node));
        if (syntax.enabledWhen) this.visitCondition(syntax.enabledWhen);
    }

    visitScreenGuardedAction(syntax: ScreenGuardedActionSyntax): void {
        this.visitNode(syntax);
        syntax.alternatives.forEach(node => this.visitScreenActionAlternative(node));
        if (syntax.otherwise !== null) this.visitScreenActionOtherwise(syntax.otherwise);
        if (syntax.navigate !== null) this.visitScreenDirective(syntax.navigate);
    }

    visitScreenActionAlternative(syntax: ScreenActionAlternativeSyntax): void {
        this.visitNode(syntax);
        this.visitCondition(syntax.condition);
        syntax.arguments.forEach(node => this.visitInteractionArgument(node));
    }

    visitScreenActionOtherwise(syntax: ScreenActionOtherwiseSyntax): void {
        this.visitNode(syntax);
        syntax.arguments.forEach(node => this.visitInteractionArgument(node));
    }

    visitInteractionArgument(syntax: InteractionArgumentSyntax): void { this.visitNode(syntax); }

    visitUiBinding(syntax: import('./Screens').UiBindingSyntax): void {
        this.visitNode(syntax);
        if (syntax.literal !== null) this.visitExpression(syntax.literal);
    }
}
