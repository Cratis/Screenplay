// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents a walker that traverses a Screenplay syntax tree and calls one method per node kind.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="IApplicationSyntaxVisitor{TApplication}"/> family hands a consumer the root of a tree and
/// leaves the walk to it. This type is the walk: every node kind has a <c>Visit&lt;Kind&gt;</c> method whose
/// default implementation visits that node's children, so a consumer derives from this and overrides only
/// the kinds it cares about. Everything it does not override still gets traversed.
/// </para>
/// <para>
/// That default is the compatibility guarantee. A node kind added to the language later arrives as a new
/// method plus a call to it from the walk of its parent - a consumer that never asked about it keeps
/// compiling and keeps walking, because the base class already knows how to descend through it.
/// </para>
/// <para>
/// The walk is pre-order: <see cref="VisitNode"/> runs for every node before the node's own method visits
/// its children, so overriding <see cref="VisitNode"/> alone sees every node in the tree, including kinds
/// that did not exist when the consumer was written. Children are visited in the order the construct is
/// written in a <c>.play</c> document rather than the order the record declares its parameters.
/// </para>
/// <para>
/// An override that calls its <c>base</c> implementation continues into the node's children; one that does
/// not prunes that subtree. Both are supported - pruning is how a consumer skips a branch it has no use
/// for. A node kind the walker does not recognize - a type derived from one of the abstract bases outside
/// this assembly, or one from a newer version of the language - is visited as a node and then left alone
/// rather than raising an error.
/// </para>
/// <para>
/// <see cref="VisitApplication"/>, <see cref="VisitProjection"/>, <see cref="VisitSpecification"/> and
/// <see cref="VisitCapture"/> are the four roots, matching the four entry points on
/// <see cref="IScreenplayCompiler"/>. Every other method is public too, so a walk can also start part way
/// down - at a single slice or a single screen, say.
/// </para>
/// </remarks>
public abstract partial class ScreenplaySyntaxWalker
{
    /// <summary>
    /// Visits any <see cref="SyntaxNode"/>, before the node's own method visits its children.
    /// </summary>
    /// <param name="node">The <see cref="SyntaxNode"/> being visited.</param>
    /// <remarks>
    /// Every node in the tree passes through here, whatever its kind. Override this to act on all of them
    /// at once; the default implementation does nothing.
    /// </remarks>
    public virtual void VisitNode(SyntaxNode node)
    {
    }

    /// <summary>
    /// Visits an <see cref="ApplicationSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ApplicationSyntax"/> to visit.</param>
    public virtual void VisitApplication(ApplicationSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.Domain is not null)
        {
            VisitDomain(syntax.Domain);
        }

        foreach (var import in syntax.Imports)
        {
            VisitImport(import);
        }

        foreach (var import in syntax.FileImports)
        {
            VisitFileImport(import);
        }

        if (syntax.TimeZone is not null) VisitTimeZone(syntax.TimeZone);
        if (syntax.DefaultLocale is not null) VisitDefaultLocale(syntax.DefaultLocale);
        if (syntax.Context is not null) VisitApplicationContext(syntax.Context);
        foreach (var system in syntax.Systems) VisitSystem(system);
        foreach (var machine in syntax.StateMachines) VisitStateMachine(machine);
        foreach (var workflow in syntax.Workflows) VisitWorkflow(workflow);
        foreach (var source in syntax.EventSources) VisitEventSource(source);

        foreach (var concept in syntax.Concepts)
        {
            VisitConcept(concept);
        }

        foreach (var type in syntax.Types ?? [])
        {
            VisitType(type);
        }

        foreach (var purpose in syntax.Purposes) VisitPurpose(purpose);
        foreach (var provide in syntax.Provides) VisitProvide(provide);
        foreach (var audience in syntax.Audiences) VisitAudience(audience);
        foreach (var availability in syntax.Availabilities) VisitAvailability(availability);
        foreach (var rehearsal in syntax.Rehearsals) VisitRehearsal(rehearsal);

        foreach (var policy in syntax.Policies)
        {
            VisitPolicy(policy);
        }

        foreach (var persona in syntax.Personas ?? [])
        {
            VisitPersona(persona);
        }

        foreach (var user in syntax.Users)
        {
            VisitUser(user);
        }

        foreach (var shape in syntax.Shapes) VisitShape(shape);
        foreach (var screen in syntax.Screens) VisitScreen(screen);

        foreach (var storyline in syntax.Storylines)
        {
            VisitStoryline(storyline);
        }

        foreach (var sink in syntax.Sinks)
        {
            VisitSink(sink);
        }

        foreach (var secret in syntax.Secrets)
        {
            VisitSecret(secret);
        }

        if (syntax.Identity is not null) VisitIdentity(syntax.Identity);

        if (syntax.Authentication is not null)
        {
            VisitAuthentication(syntax.Authentication);
        }

        if (syntax.Onboarding is not null)
        {
            VisitOnboarding(syntax.Onboarding);
        }

        VisitAgentDeclarations(syntax);

        foreach (var designSystem in syntax.DesignSystems)
        {
            VisitDesignSystem(designSystem);
        }

        foreach (var theme in syntax.Themes ?? [])
        {
            VisitTheme(theme);
        }

        foreach (var behavior in syntax.Behaviors)
        {
            VisitBehavior(behavior);
        }

        foreach (var note in syntax.StickyNotes)
        {
            VisitStickyNote(note);
        }

        foreach (var exposure in syntax.Exposures)
        {
            VisitExposure(exposure);
        }

        foreach (var instance in syntax.InstanceContributions)
        {
            VisitInstanceContributions(instance);
        }

        foreach (var trigger in syntax.Triggers ?? [])
        {
            VisitTrigger(trigger);
        }

        foreach (var uiProfile in syntax.UiProfiles ?? [])
        {
            VisitUiProfile(uiProfile);
        }

        foreach (var layout in syntax.Layouts ?? [])
        {
            VisitLayout(layout);
        }

        foreach (var module in syntax.Modules)
        {
            VisitModule(module);
        }

        foreach (var example in syntax.Examples) VisitSpecificationExample(example);

        foreach (var seed in syntax.Seeds ?? [])
        {
            VisitSeed(seed);
        }

        foreach (var pack in syntax.SampleDataPacks)
        {
            VisitSampleDataPack(pack);
        }
    }

    /// <summary>
    /// Visits a <see cref="TimeZoneSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="TimeZoneSyntax"/> to visit.</param>
    public virtual void VisitTimeZone(TimeZoneSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="DefaultLocaleSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="DefaultLocaleSyntax"/> to visit.</param>
    public virtual void VisitDefaultLocale(DefaultLocaleSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="DomainSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="DomainSyntax"/> to visit.</param>
    public virtual void VisitDomain(DomainSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits an <see cref="ImportSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="ImportSyntax"/> to visit.</param>
    public virtual void VisitImport(ImportSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="FileImportSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="FileImportSyntax"/> to visit.</param>
    public virtual void VisitFileImport(FileImportSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits an authoring-only dependency declaration.
    /// </summary>
    /// <param name="syntax">The declaration to visit.</param>
    public virtual void VisitDependsOn(DependsOnSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="ModuleSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ModuleSyntax"/> to visit.</param>
    /// <summary>
    /// Visits the behaviors attached to a structure - the inline ones, then the named attachments.
    /// </summary>
    /// <param name="behaviors">The inline behaviors.</param>
    /// <param name="usedBehaviors">The named attachments.</param>
    public virtual void VisitAttachments(IEnumerable<BehaviorSyntax> behaviors, IEnumerable<UsesBehaviorSyntax> usedBehaviors)
    {
        foreach (var behavior in behaviors)
        {
            VisitBehavior(behavior);
        }

        foreach (var uses in usedBehaviors)
        {
            VisitUsesBehavior(uses);
        }
    }

    public virtual void VisitModule(ModuleSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var purpose in syntax.Purposes) VisitPurposeReference(purpose);
        foreach (var provide in syntax.Provides) VisitProvide(provide);
        foreach (var gate in syntax.Available) VisitAvailable(gate);
        foreach (var example in syntax.Examples) VisitSpecificationExample(example);
        foreach (var dependency in syntax.DependsOn) VisitDependsOn(dependency);

        foreach (var import in syntax.FileImports)
        {
            VisitFileImport(import);
        }

        if (syntax.Authorize is not null)
        {
            VisitAuthorize(syntax.Authorize);
        }

        foreach (var screenTemplate in syntax.ScreenTemplates)
        {
            VisitScreenTemplate(screenTemplate);
        }

        foreach (var dialogTemplate in syntax.DialogTemplates ?? [])
        {
            VisitDialogTemplate(dialogTemplate);
        }

        foreach (var form in syntax.Forms ?? [])
        {
            VisitForm(form);
        }

        foreach (var contribution in syntax.Contributions ?? [])
        {
            VisitContribution(contribution);
        }

        foreach (var outlet in syntax.Outlets)
        {
            VisitOutlet(outlet);
        }

        foreach (var screen in syntax.Screens) VisitScreen(screen);

        foreach (var feature in syntax.Features)
        {
            VisitFeature(feature);
        }

        VisitAttachments(syntax.Behaviors, syntax.UsedBehaviors);
    }

    /// <summary>
    /// Visits a <see cref="LayoutSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="LayoutSyntax"/> to visit.</param>
    public virtual void VisitLayout(LayoutSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var slot in syntax.Slots)
        {
            VisitSlot(slot);
        }

        if (syntax.Arrangement is not null)
        {
            VisitArrangement(syntax.Arrangement);
        }

        VisitAttachments(syntax.Behaviors, syntax.UsedBehaviors);

        foreach (var outlet in syntax.Outlets)
        {
            VisitOutlet(outlet);
        }
    }

    /// <summary>
    /// Visits a <see cref="ScreenTemplateSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ScreenTemplateSyntax"/> to visit.</param>
    public virtual void VisitScreenTemplate(ScreenTemplateSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var slot in syntax.Slots)
        {
            VisitSlot(slot);
        }

        if (syntax.Arrangement is not null)
        {
            VisitArrangement(syntax.Arrangement);
        }

        VisitAttachments(syntax.Behaviors, syntax.UsedBehaviors);

        foreach (var content in syntax.Content)
        {
            VisitTemplateSlotContent(content);
        }

        foreach (var outlet in syntax.Outlets)
        {
            VisitOutlet(outlet);
        }
    }

    /// <summary>
    /// Visits a <see cref="DialogTemplateSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="DialogTemplateSyntax"/> to visit.</param>
    public virtual void VisitDialogTemplate(DialogTemplateSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var slot in syntax.Slots)
        {
            VisitSlot(slot);
        }

        if (syntax.Arrangement is not null)
        {
            VisitArrangement(syntax.Arrangement);
        }

        VisitAttachments(syntax.Behaviors, syntax.UsedBehaviors);

        foreach (var content in syntax.Content)
        {
            VisitTemplateSlotContent(content);
        }

        foreach (var outlet in syntax.Outlets)
        {
            VisitOutlet(outlet);
        }
    }

    /// <summary>
    /// Visits a <see cref="SlotSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="SlotSyntax"/> to visit.</param>
    public virtual void VisitSlot(SlotSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="TemplateSlotContentSyntax"/> node and the content it provides.
    /// </summary>
    /// <param name="syntax">The <see cref="TemplateSlotContentSyntax"/> to visit.</param>
    public virtual void VisitTemplateSlotContent(TemplateSlotContentSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var directive in syntax.Directives)
        {
            VisitScreenDirective(directive);
        }
    }

    /// <summary>
    /// Visits an <see cref="ExposureSyntax"/> node and the properties it exposes.
    /// </summary>
    /// <param name="syntax">The <see cref="ExposureSyntax"/> to visit.</param>
    public virtual void VisitExposure(ExposureSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var property in syntax.Properties)
        {
            VisitNode(property);
        }
    }

    /// <summary>
    /// Visits an <see cref="InstanceContributionsSyntax"/> node and the values it stores.
    /// </summary>
    /// <param name="syntax">The <see cref="InstanceContributionsSyntax"/> to visit.</param>
    public virtual void VisitInstanceContributions(InstanceContributionsSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var contribution in syntax.Contributions)
        {
            VisitNode(contribution);
            if (contribution.Value is not null) VisitExpression(contribution.Value);
            foreach (var item in contribution.Items ?? [])
            {
                VisitNode(item);
                foreach (var value in item.Values)
                {
                    VisitNode(value);
                    VisitExpression(value.Value);
                }
            }
        }
    }

    /// <summary>
    /// Visits an <see cref="ArrangementSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ArrangementSyntax"/> to visit.</param>
    public virtual void VisitArrangement(ArrangementSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.Root is not null)
        {
            VisitArrangementNode(syntax.Root);
        }

        foreach (var arrangementOverride in syntax.Overrides ?? [])
        {
            VisitArrangementOverride(arrangementOverride);
        }

        foreach (var variant in syntax.Variants ?? [])
        {
            VisitVariant(variant);
        }
    }

    /// <summary>
    /// Visits an <see cref="ArrangementNodeSyntax"/> node and its children, dispatching to
    /// <see cref="VisitArrangementContainer"/> or <see cref="VisitArrangementSlot"/> by its runtime kind.
    /// </summary>
    /// <param name="syntax">The <see cref="ArrangementNodeSyntax"/> to visit.</param>
    public virtual void VisitArrangementNode(ArrangementNodeSyntax syntax)
    {
        switch (syntax)
        {
            case ArrangementContainerSyntax container:
                VisitArrangementContainer(container);
                break;
            case ArrangementSlotSyntax slot:
                VisitArrangementSlot(slot);
                break;
        }
    }

    /// <summary>
    /// Visits an <see cref="ArrangementContainerSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ArrangementContainerSyntax"/> to visit.</param>
    public virtual void VisitArrangementContainer(ArrangementContainerSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var child in syntax.Children)
        {
            VisitArrangementNode(child);
        }
    }

    /// <summary>
    /// Visits an <see cref="ArrangementSlotSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="ArrangementSlotSyntax"/> to visit.</param>
    public virtual void VisitArrangementSlot(ArrangementSlotSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits an <see cref="ArrangementOverrideSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ArrangementOverrideSyntax"/> to visit.</param>
    public virtual void VisitArrangementOverride(ArrangementOverrideSyntax syntax)
    {
        VisitNode(syntax);

        VisitArrangementNode(syntax.Root);
    }

    /// <summary>
    /// Visits a <see cref="VariantSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="VariantSyntax"/> to visit.</param>
    public virtual void VisitVariant(VariantSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var place in syntax.Places)
        {
            VisitPlace(place);
        }
    }

    /// <summary>
    /// Visits a <see cref="PlaceSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="PlaceSyntax"/> to visit.</param>
    public virtual void VisitPlace(PlaceSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="FormSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="FormSyntax"/> to visit.</param>
    public virtual void VisitForm(FormSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.Populate is not null)
        {
            VisitFormPopulate(syntax.Populate);
        }

        foreach (var field in syntax.Fields)
        {
            VisitFormField(field);
        }

        foreach (var column in syntax.Columns)
        {
            VisitFormColumn(column);
        }

        if (syntax.Layout is not null)
        {
            VisitCommandFormLayout(syntax.Layout);
        }

        if (syntax.OnSubmit is not null)
        {
            VisitScreenNavigate(syntax.OnSubmit);
        }

        VisitAttachments(syntax.Behaviors, syntax.UsedBehaviors);
    }

    /// <summary>
    /// Visits a <see cref="FormPopulateSource"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="FormPopulateSource"/> to visit.</param>
    public virtual void VisitFormPopulate(FormPopulateSource syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="FormFieldSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="FormFieldSyntax"/> to visit.</param>
    public virtual void VisitFormField(FormFieldSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Choices is not null)
        {
            VisitNode(syntax.Choices);
        }
    }

    /// <summary>
    /// Visits a <see cref="FormColumnSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="FormColumnSyntax"/> to visit.</param>
    public virtual void VisitFormColumn(FormColumnSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="CommandFormLayoutSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="CommandFormLayoutSyntax"/> to visit.</param>
    public virtual void VisitCommandFormLayout(CommandFormLayoutSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var column in syntax.Columns) VisitFormLayoutColumn(column);
        if (syntax.ColumnGap is not null) VisitFormWidth(syntax.ColumnGap);
        if (syntax.RowGap is not null) VisitFormWidth(syntax.RowGap);
        foreach (var placement in syntax.Placements) VisitFormFieldPlacement(placement);
    }

    /// <summary>
    /// Visits a <see cref="FormLayoutColumnSyntax"/> node and its widths.
    /// </summary>
    /// <param name="syntax">The <see cref="FormLayoutColumnSyntax"/> to visit.</param>
    public virtual void VisitFormLayoutColumn(FormLayoutColumnSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Width is not null) VisitFormWidth(syntax.Width);
        if (syntax.MinWidth is not null) VisitFormWidth(syntax.MinWidth);
        if (syntax.MaxWidth is not null) VisitFormWidth(syntax.MaxWidth);
    }

    /// <summary>
    /// Visits a <see cref="FormFieldPlacementSyntax"/> node and its widths.
    /// </summary>
    /// <param name="syntax">The <see cref="FormFieldPlacementSyntax"/> to visit.</param>
    public virtual void VisitFormFieldPlacement(FormFieldPlacementSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Width is not null) VisitFormWidth(syntax.Width);
    }

    /// <summary>
    /// Visits a <see cref="FormWidthSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="FormWidthSyntax"/> to visit.</param>
    public virtual void VisitFormWidth(FormWidthSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="ContributionSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ContributionSyntax"/> to visit.</param>
    public virtual void VisitContribution(ContributionSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Destination is not null) VisitNode(syntax.Destination);

        if (syntax.Navigate is not null)
        {
            VisitScreenNavigate(syntax.Navigate);
        }

        foreach (var item in syntax.Items)
        {
            VisitOutletItem(item);
        }
    }

    /// <summary>
    /// Visits a <see cref="FeatureSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="FeatureSyntax"/> to visit.</param>
    public virtual void VisitFeature(FeatureSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var purpose in syntax.Purposes) VisitPurposeReference(purpose);
        foreach (var provide in syntax.Provides) VisitProvide(provide);
        foreach (var gate in syntax.Available) VisitAvailable(gate);
        foreach (var example in syntax.Examples) VisitSpecificationExample(example);
        foreach (var dependency in syntax.DependsOn) VisitDependsOn(dependency);

        foreach (var import in syntax.FileImports)
        {
            VisitFileImport(import);
        }

        if (syntax.Authorize is not null)
        {
            VisitAuthorize(syntax.Authorize);
        }

        foreach (var feature in syntax.Features)
        {
            VisitFeature(feature);
        }

        foreach (var screen in syntax.Screens) VisitScreen(screen);

        foreach (var slice in syntax.Slices)
        {
            VisitSlice(slice);
        }

        foreach (var contribution in syntax.Contributions ?? [])
        {
            VisitContribution(contribution);
        }

        foreach (var outlet in syntax.Outlets)
        {
            VisitOutlet(outlet);
        }

        VisitAttachments(syntax.Behaviors, syntax.UsedBehaviors);
    }

    /// <summary>
    /// Visits a <see cref="SliceSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SliceSyntax"/> to visit.</param>
    public virtual void VisitSlice(SliceSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var purpose in syntax.Purposes) VisitPurposeReference(purpose);
        foreach (var provide in syntax.Provides) VisitProvide(provide);
        foreach (var gate in syntax.Available) VisitAvailable(gate);
        foreach (var placement in syntax.Placements) VisitNode(placement);
        foreach (var example in syntax.Examples) VisitSpecificationExample(example);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        foreach (var used in syntax.UsedScreens) VisitUsesScreen(used);

        foreach (var command in syntax.Commands)
        {
            VisitCommand(command);
        }

        foreach (var operation in syntax.Operations) VisitOperation(operation);

        foreach (var @event in syntax.Events)
        {
            VisitEvent(@event);
        }

        foreach (var constraint in syntax.Constraints)
        {
            VisitConstraint(constraint);
        }

        foreach (var query in syntax.Queries)
        {
            VisitQuery(query);
        }

        foreach (var projection in syntax.Projections)
        {
            VisitProjection(projection);
        }

        foreach (var readModel in syntax.ReadModels ?? [])
        {
            VisitReadModel(readModel);
        }

        foreach (var graph in syntax.Graphs)
        {
            VisitGraph(graph);
        }

        foreach (var graphProjection in syntax.GraphProjections)
        {
            VisitGraphProjection(graphProjection);
        }

        foreach (var graphQuery in syntax.GraphQueries)
        {
            VisitGraphQuery(graphQuery);
        }

        foreach (var reducer in syntax.Reducers ?? [])
        {
            VisitReducer(reducer);
        }

        foreach (var capture in syntax.Captures)
        {
            VisitCapture(capture);
        }

        foreach (var reaction in syntax.Reactions)
        {
            VisitReaction(reaction);
        }

        foreach (var screen in syntax.Screens)
        {
            VisitScreen(screen);
        }

        foreach (var specification in syntax.Specifications)
        {
            VisitSpecification(specification);
        }
    }

    /// <summary>
    /// Visits a <see cref="PropertySyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="PropertySyntax"/> to visit.</param>
    public virtual void VisitProperty(PropertySyntax syntax)
    {
        VisitNode(syntax);
        VisitTypeRef(syntax.Type);
    }

    /// <summary>
    /// Visits a <see cref="TypeRefSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="TypeRefSyntax"/> to visit.</param>
    public virtual void VisitTypeRef(TypeRefSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="TagSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="TagSyntax"/> to visit.</param>
    public virtual void VisitTag(TagSyntax syntax)
    {
        VisitNode(syntax);
        VisitExpression(syntax.Value);
    }

    /// <summary>
    /// Visits a <see cref="CodeBlockSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="CodeBlockSyntax"/> to visit.</param>
    public virtual void VisitCodeBlock(CodeBlockSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="FileReferenceSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="FileReferenceSyntax"/> to visit.</param>
    public virtual void VisitFileReference(FileReferenceSyntax syntax) => VisitNode(syntax);
}
