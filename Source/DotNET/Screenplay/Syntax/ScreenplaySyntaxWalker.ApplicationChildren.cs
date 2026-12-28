// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Screenplay.Syntax;

public abstract partial class ScreenplaySyntaxWalker
{
    void VisitApplicationHeader(ApplicationSyntax syntax)
    {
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
        if (syntax.Platform is not null) VisitPlatform(syntax.Platform);
    }

    void VisitApplicationRuntime(ApplicationSyntax syntax)
    {
        if (syntax.Context is not null) VisitApplicationContext(syntax.Context);
        foreach (var system in syntax.Systems) VisitSystem(system);
        foreach (var machine in syntax.StateMachines) VisitStateMachine(machine);
        foreach (var workflow in syntax.Workflows) VisitWorkflow(workflow);
        foreach (var source in syntax.EventSources) VisitEventSource(source);
    }

    void VisitApplicationTypes(ApplicationSyntax syntax)
    {
        foreach (var concept in syntax.Concepts)
        {
            VisitConcept(concept);
        }

        foreach (var type in syntax.Types ?? [])
        {
            VisitType(type);
        }
    }

    void VisitApplicationIntent(ApplicationSyntax syntax)
    {
        foreach (var purpose in syntax.Purposes) VisitPurpose(purpose);
        foreach (var provide in syntax.Provides) VisitProvide(provide);
        foreach (var audience in syntax.Audiences) VisitAudience(audience);
        foreach (var availability in syntax.Availabilities) VisitAvailability(availability);
        foreach (var rehearsal in syntax.Rehearsals) VisitRehearsal(rehearsal);
    }

    void VisitApplicationActorsAndScreens(ApplicationSyntax syntax)
    {
        foreach (var role in syntax.Roles) VisitRole(role);
        foreach (var group in syntax.Groups) VisitGroup(group);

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
    }

    void VisitApplicationServicesAndIdentity(ApplicationSyntax syntax)
    {
        foreach (var storyline in syntax.Storylines)
        {
            VisitStoryline(storyline);
        }

        foreach (var sink in syntax.Sinks)
        {
            VisitSink(sink);
        }

        foreach (var service in syntax.Services)
        {
            VisitService(service);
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
    }

    void VisitApplicationDesignAndComposition(ApplicationSyntax syntax)
    {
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
    }

    void VisitApplicationStructure(ApplicationSyntax syntax)
    {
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
    }

    void VisitApplicationExampleData(ApplicationSyntax syntax)
    {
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
}
