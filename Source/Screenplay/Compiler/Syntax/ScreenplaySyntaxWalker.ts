// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { AgentOperationSyntax, AgentTokensSyntax, AgentsSyntax, PlatformSyntax } from './Agents';
import type { PersonaSyntax, StickyNoteSyntax, UserSyntax } from './Authorization';
import type { DefaultLocaleSyntax, TimeZoneSyntax } from './Calendar';
import type { ClaimIdentitySourceSyntax } from './ClaimIdentitySourceSyntax';
import type { CodeIdentitySourceSyntax } from './CodeIdentitySourceSyntax';
import type { ConceptSyntax, DomainSyntax, ImportSyntax, TypeSyntax } from './Declarations';
import type { DesignSystemSyntax, ThemeSyntax } from './DesignSystemSyntax';
import type { FileIdentitySourceSyntax } from './FileIdentitySourceSyntax';
import type { GenerationSyntax } from './GenerationSyntax';
import type { IdentityDetailSyntax } from './IdentityDetailSyntax';
import type { IdentitySourceSyntax } from './IdentitySourceSyntax';
import type { IdentitySyntax } from './IdentitySyntax';
import type { PurposeReferenceSyntax, PurposeSyntax, PurposeTransferSyntax } from './Purposes';
import type { QueryIdentitySourceSyntax } from './QueryIdentitySourceSyntax';
import type { RehearsalGrantSyntax, RehearsalOverridesSyntax, RehearsalSuspensionSyntax, RehearsalSyntax } from './Rehearsal';
import type { RoleCarriesSyntax, RoleSyntax } from './Role';
import type { GroupSyntax } from './Group';
import { ScreenPresentationSyntaxWalker } from './ScreenPresentationSyntaxWalker';
import type { SeedSyntax } from './Seeds';
import type { ScreenProvisionSyntax, ShapeSyntax, UsesScreenSyntax } from './Shapes';
import type { SinkSyntax } from './Sinks';
import type { ServiceSyntax } from './Services';
import type { StorylineStepSyntax, StorylineSyntax } from './Storylines';
import type { ApplicationContextSyntax, ApplicationSyntax, ContextMemberSyntax, DependsOnSyntax, FeatureSyntax, FileImportSyntax, ModuleSyntax, SliceSyntax } from './Structure';
import type { SyntaxNode } from './SyntaxNode';

// Walks a whole syntax tree, depth first, in the order the C# ScreenplaySyntaxWalker does. Every visit
// method calls visitNode and then walks the node's children, so an emitter overrides only the nodes it
// cares about - and calls the base method when it still wants the children walked.
export abstract class ScreenplaySyntaxWalker extends ScreenPresentationSyntaxWalker {
    visitNode(_node: SyntaxNode): void {}

    visitApplication(syntax: ApplicationSyntax): void {
        this.visitNode(syntax);
        this.walkApplicationContext(syntax);
        this.walkApplicationDeclarations(syntax);
        this.walkApplicationPresentation(syntax);
        this.walkApplicationComposition(syntax);
        this.walkApplicationAccess(syntax);
        this.walkApplicationContents(syntax);
    }

    private walkApplicationContext(syntax: ApplicationSyntax): void {
        if (syntax.domain !== null) this.visitDomain(syntax.domain);
        if (syntax.timeZone != null) this.visitTimeZone(syntax.timeZone);
        if (syntax.defaultLocale != null) this.visitDefaultLocale(syntax.defaultLocale);
        if (syntax.platform != null) this.visitPlatform(syntax.platform);
        if (syntax.context != null) this.visitApplicationContext(syntax.context);
        syntax.imports.forEach(node => this.visitImport(node));
        syntax.fileImports.forEach(node => this.visitFileImport(node));
    }

    private walkApplicationDeclarations(syntax: ApplicationSyntax): void {
        syntax.systems?.forEach(node => this.visitSystem(node));
        syntax.stateMachines?.forEach(node => this.visitStateMachine(node));
        syntax.workflows?.forEach(node => this.visitWorkflow(node));
        syntax.eventSources?.forEach(node => this.visitEventSource(node));
        syntax.concepts.forEach(node => this.visitConcept(node));
        syntax.types.forEach(node => this.visitType(node));
        syntax.personas.forEach(node => this.visitPersona(node));
        (syntax.users ?? []).forEach(node => this.visitUser(node));
        (syntax.shapes ?? []).forEach(node => this.visitShape(node));
    }

    private walkApplicationPresentation(syntax: ApplicationSyntax): void {
        (syntax.screens ?? []).forEach(node => this.visitScreen(node));
        (syntax.storylines ?? []).forEach(node => this.visitStoryline(node));
        (syntax.sinks ?? []).forEach(node => this.visitSink(node));
        (syntax.services ?? []).forEach(node => this.visitService(node));
        (syntax.secrets ?? []).forEach(node => this.visitSecret(node));
        syntax.roles?.forEach(node => this.visitRole(node));
        syntax.groups?.forEach(node => this.visitGroup(node));
        syntax.policies?.forEach(node => this.visitPolicy(node));
        syntax.stickyNotes?.forEach(node => this.visitStickyNote(node));
    }

    private walkApplicationComposition(syntax: ApplicationSyntax): void {
        syntax.exposures?.forEach(node => {
            this.visitNode(node);
            node.properties.forEach(property => this.visitNode(property));
        });
        syntax.instanceContributions?.forEach(node => {
            this.visitNode(node);
            node.contributions.forEach(contribution => {
                this.visitNode(contribution);
                if (contribution.value !== null) this.visitExpression(contribution.value);
                contribution.items.forEach(item => {
                    this.visitNode(item);
                    item.values.forEach(value => {
                        this.visitNode(value);
                        this.visitExpression(value.value);
                    });
                });
            });
        });
    }

    private walkApplicationAccess(syntax: ApplicationSyntax): void {
        if (syntax.identity != null) this.visitIdentity(syntax.identity);
        syntax.purposes?.forEach(node => this.visitPurpose(node));
        syntax.provides?.forEach(node => this.visitProvide(node));
        syntax.audiences?.forEach(node => this.visitAudience(node));
        syntax.availabilities?.forEach(node => this.visitAvailability(node));
        syntax.rehearsals?.forEach(node => this.visitRehearsal(node));
    }

    private walkApplicationContents(syntax: ApplicationSyntax): void {
        syntax.seeds?.forEach(node => this.visitSeed(node));
        if (syntax.agents != null) this.visitAgents(syntax.agents);
        syntax.designSystems?.forEach(node => this.visitDesignSystem(node));
        syntax.themes?.forEach(node => this.visitTheme(node));
        this.visitApplicationInteractions(syntax);
        syntax.modules.forEach(node => this.visitModule(node));
        syntax.examples?.forEach(node => this.visitSpecificationExample(node));
    }

    visitAgents(syntax: AgentsSyntax): void {
        this.visitNode(syntax);
        if (syntax.tokens != null) this.visitAgentTokens(syntax.tokens);
        syntax.operations.forEach(operation => this.visitAgentOperation(operation));
    }

    visitAgentTokens(syntax: AgentTokensSyntax): void { this.visitNode(syntax); }

    visitAgentOperation(syntax: AgentOperationSyntax): void { this.visitNode(syntax); }

    visitDesignSystem(syntax: DesignSystemSyntax): void {
        this.visitNode(syntax);
        syntax.tokens.forEach(category => {
            this.visitNode(category);
            category.tokens.forEach(token => this.visitNode(token));
        });
        syntax.components.forEach(component => {
            this.visitNode(component);
            component.variants.forEach(variant => {
                this.visitNode(variant);
                variant.parts.forEach(part => this.visitNode(part));
                variant.states.forEach(state => {
                    this.visitNode(state);
                    state.parts.forEach(part => this.visitNode(part));
                });
            });
        });
        if (syntax.words !== null) {
            this.visitNode(syntax.words);
            syntax.words.voice.forEach(entry => this.visitNode(entry));
            syntax.words.naming.forEach(entry => this.visitNode(entry));
        }
        syntax.rules.forEach(rule => this.visitNode(rule));
    }

    visitTheme(syntax: ThemeSyntax): void {
        this.visitNode(syntax);
        (syntax.palette ?? []).forEach(entry => this.visitNode(entry));
        (syntax.values ?? []).forEach(entry => this.visitNode(entry));
        (syntax.modeValues ?? []).forEach(block => {
            this.visitNode(block);
            block.values.forEach(entry => this.visitNode(entry));
        });
    }

    visitIdentity(syntax: IdentitySyntax): void {
        this.visitNode(syntax);
        syntax.details.forEach(detail => this.visitIdentityDetail(detail));
    }

    visitIdentityDetail(syntax: IdentityDetailSyntax): void {
        this.visitNode(syntax);
        this.visitTypeRef(syntax.type);
        this.visitIdentitySource(syntax.source);
    }

    visitIdentitySource(syntax: IdentitySourceSyntax): void {
        switch (syntax.kind) {
            case 'ClaimIdentitySourceSyntax': this.visitClaimIdentitySource(syntax); break;
            case 'QueryIdentitySourceSyntax': this.visitQueryIdentitySource(syntax); break;
            case 'CodeIdentitySourceSyntax': this.visitCodeIdentitySource(syntax); break;
            case 'FileIdentitySourceSyntax': this.visitFileIdentitySource(syntax); break;
            default: this.visitNode(syntax); break;
        }
    }

    visitClaimIdentitySource(syntax: ClaimIdentitySourceSyntax): void { this.visitNode(syntax); }

    visitQueryIdentitySource(syntax: QueryIdentitySourceSyntax): void { this.visitNode(syntax); this.visitExpression(syntax.by); }

    visitCodeIdentitySource(syntax: CodeIdentitySourceSyntax): void { this.visitNode(syntax); this.visitCodeBlock(syntax.code); }

    visitFileIdentitySource(syntax: FileIdentitySourceSyntax): void { this.visitNode(syntax); this.visitFileReference(syntax.file); }

    visitRehearsal(syntax: RehearsalSyntax): void {
        this.visitNode(syntax);
        syntax.available?.forEach(node => this.visitAvailable(node));
        if (syntax.authorize) this.visitAuthorize(syntax.authorize);
        if (syntax.overrides) this.visitRehearsalOverrides(syntax.overrides);
        syntax.grants.forEach(node => this.visitRehearsalGrant(node));
        syntax.suspends.forEach(node => this.visitRehearsalSuspension(node));
    }

    visitRehearsalOverrides(syntax: RehearsalOverridesSyntax): void {
        this.visitNode(syntax);
        this.visitAvailable(syntax.available);
        if (syntax.authorize) this.visitAuthorize(syntax.authorize);
    }

    visitRehearsalGrant(syntax: RehearsalGrantSyntax): void { this.visitNode(syntax); }

    visitRehearsalSuspension(syntax: RehearsalSuspensionSyntax): void { this.visitNode(syntax); }

    visitRole(syntax: RoleSyntax): void {
        this.visitNode(syntax);
        syntax.carries.forEach(node => this.visitRoleCarries(node));
    }

    visitRoleCarries(syntax: RoleCarriesSyntax): void { this.visitNode(syntax); }

    visitGroup(syntax: GroupSyntax): void { this.visitNode(syntax); }

    visitPurpose(syntax: PurposeSyntax): void {
        this.visitNode(syntax);
        syntax.transfers.forEach(node => this.visitPurposeTransfer(node));
    }

    visitPurposeReference(syntax: PurposeReferenceSyntax): void { this.visitNode(syntax); }

    visitPurposeTransfer(syntax: PurposeTransferSyntax): void { this.visitNode(syntax); }

    visitSeed(syntax: SeedSyntax): void {
        this.visitNode(syntax);
        syntax.groups.forEach(group => {
            this.visitNode(group);
            group.events.forEach(event => { this.visitNode(event); event.properties.forEach(property => this.visitPropertyMapping(property)); });
        });
    }

    visitPersona(syntax: PersonaSyntax): void {
        this.visitNode(syntax);
    }

    visitUser(syntax: UserSyntax): void {
        this.visitNode(syntax);
    }

    visitStoryline(syntax: StorylineSyntax): void {
        this.visitNode(syntax);
        syntax.steps.forEach(step => this.visitStorylineStep(step));
    }

    visitShape(syntax: ShapeSyntax): void {
        this.visitNode(syntax);
        syntax.properties.forEach(property => this.visitProperty(property));
    }

    visitUsesScreen(syntax: UsesScreenSyntax): void {
        this.visitNode(syntax);
        syntax.provisions.forEach(provision => this.visitScreenProvision(provision));
    }

    visitScreenProvision(syntax: ScreenProvisionSyntax): void {
        this.visitNode(syntax);
        syntax.mappings.forEach(mapping => this.visitNode(mapping));
    }

    visitStorylineStep(syntax: StorylineStepSyntax): void {
        this.visitNode(syntax);
    }

    visitSink(syntax: SinkSyntax): void {
        this.visitNode(syntax);
        if (syntax.external !== undefined && syntax.external !== null) this.visitNode(syntax.external);
    }

    visitService(syntax: ServiceSyntax): void {
        this.visitNode(syntax);
        syntax.operations.forEach(operation => {
            this.visitNode(operation);
            operation.headers.forEach(header => this.visitNode(header));
            (operation.bodySecrets ?? []).forEach(secret => this.visitNode(secret));
        });
        if (syntax.managedIdentity !== undefined && syntax.managedIdentity !== null) this.visitNode(syntax.managedIdentity);
    }

    visitStickyNote(syntax: StickyNoteSyntax): void {
        this.visitNode(syntax);
    }

    visitDomain(syntax: DomainSyntax): void {
        this.visitNode(syntax);
    }

    visitImport(syntax: ImportSyntax): void {
        this.visitNode(syntax);
    }

    visitFileImport(syntax: FileImportSyntax): void {
        this.visitNode(syntax);
    }

    visitGeneration(syntax: GenerationSyntax): void {
        this.visitNode(syntax);
        if (syntax.file) this.visitFileReference(syntax.file);
        if (syntax.code) this.visitCodeBlock(syntax.code);
    }

    visitConcept(syntax: ConceptSyntax): void {
        this.visitNode(syntax);
        syntax.attributes.forEach(node => this.visitNode(node));
        if (syntax.generation) this.visitGeneration(syntax.generation);
        syntax.validations?.forEach(node => this.visitValidate(node));
    }

    visitType(syntax: TypeSyntax): void {
        this.visitNode(syntax);
        syntax.properties.forEach(node => this.visitProperty(node));
    }

    visitDependsOn(syntax: DependsOnSyntax): void { this.visitNode(syntax); }

    visitModule(syntax: ModuleSyntax): void {
        this.visitNode(syntax);
        this.walkScopeDeclarations(syntax);
        syntax.fileImports.forEach(node => this.visitFileImport(node));
        if (syntax.authorize !== null) this.visitAuthorize(syntax.authorize);
        this.visitModuleInteractions(syntax);
        syntax.contributions?.forEach(node => this.visitContribution(node));
        syntax.outlets?.forEach(node => this.visitOutlet(node));
        syntax.screens?.forEach(node => this.visitScreen(node));
        syntax.features.forEach(node => this.visitFeature(node));
    }

    visitFeature(syntax: FeatureSyntax): void {
        this.visitNode(syntax);
        this.walkScopeDeclarations(syntax);
        syntax.fileImports.forEach(node => this.visitFileImport(node));
        if (syntax.authorize !== null) this.visitAuthorize(syntax.authorize);
        syntax.features.forEach(node => this.visitFeature(node));
        syntax.contributions?.forEach(node => this.visitContribution(node));
        syntax.screens?.forEach(node => this.visitScreen(node));
        syntax.scenarios?.forEach(node => this.visitScenario(node));
        syntax.slices.forEach(node => this.visitSlice(node));
        syntax.outlets?.forEach(node => this.visitOutlet(node));
    }

    private walkScopeDeclarations(syntax: ModuleSyntax | FeatureSyntax): void {
        syntax.purposes?.forEach(node => this.visitPurposeReference(node));
        syntax.provides?.forEach(node => this.visitProvide(node));
        syntax.available?.forEach(node => this.visitAvailable(node));
        syntax.examples?.forEach(node => this.visitSpecificationExample(node));
        syntax.dependsOn?.forEach(node => this.visitDependsOn(node));
    }

    visitSlice(syntax: SliceSyntax): void {
        this.visitNode(syntax);
        this.walkSliceDeclarations(syntax);
        syntax.commands.forEach(node => this.visitCommand(node));
        syntax.operations?.forEach(node => this.visitOperation(node));
        syntax.events.forEach(node => this.visitEvent(node));
        syntax.constraints.forEach(node => this.visitConstraint(node));
        syntax.queries.forEach(node => this.visitQuery(node));
        syntax.projections.forEach(node => this.visitProjection(node));
        syntax.readModels.forEach(node => this.visitReadModel(node));
        syntax.graphs?.forEach(node => this.visitGraph(node));
        syntax.graphProjections?.forEach(node => this.visitGraphProjection(node));
        syntax.graphQueries?.forEach(node => this.visitGraphQuery(node));
        syntax.captures.forEach(node => this.visitCapture(node));
        syntax.reactions.forEach(node => this.visitReaction(node));
        syntax.screens.forEach(node => this.visitScreen(node));
        syntax.specifications.forEach(node => this.visitSpecification(node));
    }

    private walkSliceDeclarations(syntax: SliceSyntax): void {
        syntax.purposes?.forEach(node => this.visitPurposeReference(node));
        syntax.provides?.forEach(node => this.visitProvide(node));
        syntax.available?.forEach(node => this.visitAvailable(node));
        syntax.placements?.forEach(node => this.visitNode(node));
        syntax.examples?.forEach(node => this.visitSpecificationExample(node));
        syntax.usedScreens?.forEach(node => this.visitUsesScreen(node));
    }

    visitApplicationContext(syntax: ApplicationContextSyntax): void {
        this.visitNode(syntax);
        syntax.members.forEach(member => this.visitContextMember(member));
    }

    visitContextMember(syntax: ContextMemberSyntax): void { this.visitNode(syntax); }

    visitTimeZone(syntax: TimeZoneSyntax): void { this.visitNode(syntax); }

    visitDefaultLocale(syntax: DefaultLocaleSyntax): void { this.visitNode(syntax); }

    visitPlatform(syntax: PlatformSyntax): void { this.visitNode(syntax); }
}
