// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Traversal of the document level declarations - concepts, types, events, personas, authentication and seeds.
/// </summary>
public abstract partial class ScreenplaySyntaxWalker
{
    /// <summary>
    /// Visits a <see cref="ConceptSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ConceptSyntax"/> to visit.</param>
    public virtual void VisitConcept(ConceptSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        foreach (var attribute in syntax.Attributes)
        {
            VisitConceptAttribute(attribute);
        }

        if (syntax.Generation is not null) VisitGeneration(syntax.Generation);

        foreach (var validation in syntax.Validations ?? [])
        {
            VisitValidate(validation);
        }
    }

    /// <summary>
    /// Visits a <see cref="ConceptAttributeSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="ConceptAttributeSyntax"/> to visit.</param>
    public virtual void VisitConceptAttribute(ConceptAttributeSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a concept generation strategy.
    /// </summary>
    /// <param name="syntax">The strategy to visit.</param>
    public virtual void VisitGeneration(GenerationSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.File is not null) VisitFileReference(syntax.File);
        if (syntax.Code is not null) VisitCodeBlock(syntax.Code);
    }

    /// <summary>
    /// Visits a <see cref="TypeSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="TypeSyntax"/> to visit.</param>
    public virtual void VisitType(TypeSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        foreach (var property in syntax.Properties)
        {
            VisitProperty(property);
        }
    }

    /// <summary>
    /// Visits an <see cref="EventSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="EventSyntax"/> to visit.</param>
    public virtual void VisitEvent(EventSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        foreach (var property in syntax.Properties)
        {
            VisitProperty(property);
        }

        foreach (var tag in syntax.Tags ?? [])
        {
            VisitTag(tag);
        }
    }

    /// <summary>
    /// Visits a <see cref="PersonaSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="PersonaSyntax"/> to visit.</param>
    public virtual void VisitPersona(PersonaSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="UserSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="UserSyntax"/> to visit.</param>
    public virtual void VisitUser(UserSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="StorylineSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="StorylineSyntax"/> to visit.</param>
    public virtual void VisitStoryline(StorylineSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var step in syntax.Steps)
        {
            VisitStorylineStep(step);
        }
    }

    /// <summary>
    /// Visits a <see cref="ShapeSyntax"/> node and its fields.
    /// </summary>
    /// <param name="syntax">The <see cref="ShapeSyntax"/> to visit.</param>
    public virtual void VisitShape(ShapeSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var property in syntax.Properties)
        {
            VisitProperty(property);
        }
    }

    /// <summary>
    /// Visits a <see cref="UsesScreenSyntax"/> node and its provisions.
    /// </summary>
    /// <param name="syntax">The <see cref="UsesScreenSyntax"/> to visit.</param>
    public virtual void VisitUsesScreen(UsesScreenSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var provision in syntax.Provisions)
        {
            VisitScreenProvision(provision);
        }
    }

    /// <summary>
    /// Visits a <see cref="ScreenProvisionSyntax"/> node and its mappings.
    /// </summary>
    /// <param name="syntax">The <see cref="ScreenProvisionSyntax"/> to visit.</param>
    public virtual void VisitScreenProvision(ScreenProvisionSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var mapping in syntax.Mappings)
        {
            VisitNode(mapping);
        }
    }

    /// <summary>
    /// Visits a <see cref="StorylineStepSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="StorylineStepSyntax"/> to visit.</param>
    public virtual void VisitStorylineStep(StorylineStepSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="SinkSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="SinkSyntax"/> to visit.</param>
    public virtual void VisitSink(SinkSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.External is { } external) VisitNode(external);
    }

    /// <summary>
    /// Visits a <see cref="ServiceSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="ServiceSyntax"/> to visit.</param>
    public virtual void VisitService(ServiceSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var operation in syntax.Operations)
        {
            VisitNode(operation);
            foreach (var header in operation.Headers) VisitNode(header);
        }
    }

    /// <summary>
    /// Visits a <see cref="SecretSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="SecretSyntax"/> to visit.</param>
    public virtual void VisitSecret(SecretSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="StickyNoteSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="StickyNoteSyntax"/> to visit.</param>
    public virtual void VisitStickyNote(StickyNoteSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits a <see cref="ReadModelSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ReadModelSyntax"/> to visit.</param>
    public virtual void VisitReadModel(ReadModelSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.Stream is not null) VisitCommandStream(syntax.Stream);
        foreach (var candidate in syntax.StreamCandidates) VisitCommandStream(candidate);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        foreach (var property in syntax.Properties)
        {
            VisitProperty(property);
        }
    }

    /// <summary>
    /// Visits a <see cref="ReducerSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ReducerSyntax"/> to visit.</param>
    public virtual void VisitReducer(ReducerSyntax syntax)
    {
        VisitNode(syntax);
        if (syntax.From is not null) VisitObserverFilter(syntax.From);

        foreach (var rule in syntax.Rules)
        {
            VisitReducerRule(rule);
        }
    }

    /// <summary>
    /// Visits a <see cref="ReducerRuleSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="ReducerRuleSyntax"/> to visit.</param>
    public virtual void VisitReducerRule(ReducerRuleSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        if (syntax.Code is not null)
        {
            VisitCodeBlock(syntax.Code);
        }
    }

    /// <summary>
    /// Visits an <see cref="AuthenticationSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="AuthenticationSyntax"/> to visit.</param>
    public virtual void VisitAuthentication(AuthenticationSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var provider in syntax.Providers)
        {
            VisitAuthenticationProvider(provider);
        }
    }

    /// <summary>
    /// Visits an <see cref="AuthenticationProviderSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="AuthenticationProviderSyntax"/> to visit.</param>
    public virtual void VisitAuthenticationProvider(AuthenticationProviderSyntax syntax) => VisitNode(syntax);

    /// <summary>
    /// Visits an <see cref="OnboardingSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="OnboardingSyntax"/> to visit.</param>
    public virtual void VisitOnboarding(OnboardingSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.Signup is { } signup)
        {
            VisitNode(signup);
        }

        foreach (var invitation in syntax.Invitations)
        {
            VisitNode(invitation);
        }

        if (syntax.LegalTerms is { } terms)
        {
            VisitNode(terms);
            foreach (var document in terms.Documents)
            {
                VisitFileReference(document);
            }
        }

        if (syntax.Offering is { } offering)
        {
            VisitNode(offering);
        }

        if (syntax.Emails is { } emails)
        {
            VisitNode(emails);
            foreach (var template in emails.Templates)
            {
                VisitNode(template);
                VisitFileReference(template.File);
            }

            if (emails.Images is { } images)
            {
                VisitNode(images);
            }
        }
    }

    /// <summary>
    /// Visits a <see cref="UiProfileSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="UiProfileSyntax"/> to visit.</param>
    public virtual void VisitUiProfile(UiProfileSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.Root is { } root)
        {
            VisitNode(root);
            foreach (var option in root.Options)
            {
                VisitNode(option);
            }
        }

        if (syntax.Identity is { } identity)
        {
            VisitNode(identity);
        }

        if (syntax.Appearance is { } appearance)
        {
            VisitNode(appearance);
        }

        if (syntax.NewScreenTemplate is { } newScreenTemplate)
        {
            VisitNode(newScreenTemplate);
        }

        if (syntax.SampleData is { } selection)
        {
            VisitSampleDataSelection(selection);
        }
    }

    /// <summary>
    /// Visits a <see cref="SampleDataSelectionSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SampleDataSelectionSyntax"/> to visit.</param>
    public virtual void VisitSampleDataSelection(SampleDataSelectionSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.Active is not null)
        {
            VisitNode(syntax.Active);
        }

        foreach (var mapping in syntax.Mappings)
        {
            VisitNode(mapping);
        }

        foreach (var binding in syntax.Bindings)
        {
            VisitNode(binding);
            VisitNode(binding.Pack);
        }
    }

    /// <summary>
    /// Visits a <see cref="ThemeSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="ThemeSyntax"/> to visit.</param>
    public virtual void VisitTheme(ThemeSyntax syntax)
    {
        VisitNode(syntax);
        VisitAssignments(syntax.Palette);
        VisitAssignments(syntax.Values);
        foreach (var mode in syntax.ModeValues)
        {
            VisitNode(mode);
            VisitAssignments(mode.Values);
        }
    }

    /// <summary>
    /// Visits a <see cref="DesignSystemSyntax"/> node.
    /// </summary>
    /// <param name="syntax">The <see cref="DesignSystemSyntax"/> to visit.</param>
    public virtual void VisitDesignSystem(DesignSystemSyntax syntax)
    {
        VisitNode(syntax);
        foreach (var category in syntax.Tokens)
        {
            VisitNode(category);
            foreach (var token in category.Tokens)
            {
                VisitNode(token);
            }
        }

        foreach (var component in syntax.Components)
        {
            VisitNode(component);
            foreach (var variant in component.Variants)
            {
                VisitNode(variant);
                VisitAssignments(variant.Parts);
                foreach (var state in variant.States)
                {
                    VisitNode(state);
                    VisitAssignments(state.Parts);
                }
            }
        }

        if (syntax.Words is { } words)
        {
            VisitNode(words);
            VisitAssignments(words.Voice);
            VisitAssignments(words.Naming);
        }

        foreach (var rule in syntax.Rules)
        {
            VisitNode(rule);
        }
    }

    /// <summary>
    /// Visits a <see cref="TriggerSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="TriggerSyntax"/> to visit.</param>
    public virtual void VisitTrigger(TriggerSyntax syntax)
    {
        VisitNode(syntax);

        if (syntax.File is not null)
        {
            VisitFileReference(syntax.File);
        }

        foreach (var datum in syntax.Data)
        {
            VisitTriggerData(datum);
        }
    }

    /// <summary>
    /// Visits a <see cref="SeedSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SeedSyntax"/> to visit.</param>
    public virtual void VisitSeed(SeedSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var group in syntax.Groups)
        {
            VisitSeedGroup(group);
        }
    }

    /// <summary>
    /// Visits a <see cref="SeedGroupSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SeedGroupSyntax"/> to visit.</param>
    public virtual void VisitSeedGroup(SeedGroupSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var @event in syntax.Events)
        {
            VisitSeedEvent(@event);
        }
    }

    /// <summary>
    /// Visits a <see cref="SeedEventSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SeedEventSyntax"/> to visit.</param>
    public virtual void VisitSeedEvent(SeedEventSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var property in syntax.Properties)
        {
            VisitPropertyMapping(property);
        }
    }

    /// <summary>
    /// Visits a <see cref="SampleDataPackSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SampleDataPackSyntax"/> to visit.</param>
    public virtual void VisitSampleDataPack(SampleDataPackSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var set in syntax.Sets)
        {
            VisitSampleDataSet(set);
        }
    }

    /// <summary>
    /// Visits a <see cref="SampleDataSetSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SampleDataSetSyntax"/> to visit.</param>
    public virtual void VisitSampleDataSet(SampleDataSetSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var row in syntax.Rows)
        {
            VisitSampleDataRow(row);
        }
    }

    /// <summary>
    /// Visits a <see cref="SampleDataRowSyntax"/> node and its children.
    /// </summary>
    /// <param name="syntax">The <see cref="SampleDataRowSyntax"/> to visit.</param>
    public virtual void VisitSampleDataRow(SampleDataRowSyntax syntax)
    {
        VisitNode(syntax);

        foreach (var field in syntax.Fields)
        {
            VisitNode(field);
            foreach (var row in field.Rows)
            {
                VisitSampleDataRow(row);
            }
        }
    }

    void VisitAssignments(IEnumerable<DesignAssignmentSyntax> assignments)
    {
        foreach (var assignment in assignments)
        {
            VisitNode(assignment);
        }
    }
}
