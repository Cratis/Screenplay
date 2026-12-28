// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Languages;
using Cratis.Screenplay.Syntax.Serialization;
using Cratis.Screenplay.Syntax.Specifications;

namespace Cratis.Screenplay.Syntax;

/// <summary>
/// Represents the root of a Screenplay document - the application being described.
/// </summary>
/// <param name="Imports">The <see cref="ImportSyntax">imports</see> declared at the top of the document.</param>
/// <param name="Concepts">The <see cref="ConceptSyntax">concepts</see> declared in the document.</param>
/// <param name="Policies">The <see cref="PolicySyntax">policies</see> declared in the document.</param>
/// <param name="Modules">The <see cref="ModuleSyntax">modules</see> declared in the document.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
/// <param name="Domain">The optional <see cref="DomainSyntax"/> the document belongs to.</param>
/// <param name="Personas">The <see cref="PersonaSyntax">personas</see> declared in the document.</param>
/// <param name="Seeds">The <see cref="SeedSyntax">seed blocks</see> declared in the document.</param>
/// <param name="Authentication">The optional <see cref="AuthenticationSyntax"/> declaring the identity providers of the application.</param>
/// <param name="Types">The <see cref="TypeSyntax">composite value types</see> declared in the document.</param>
/// <param name="UiProfiles">The <see cref="UiProfileSyntax">ui profiles</see> declared in the document.</param>
/// <param name="Themes">The <see cref="ThemeSyntax">themes</see> declared in the document.</param>
/// <param name="Triggers">The <see cref="TriggerSyntax">triggers</see> declared in the document.</param>
/// <param name="Layouts">The <see cref="LayoutSyntax">layouts</see> declared in the document - the base navigational shells a <see cref="UiProfileSyntax"/> selects from.</param>
public record ApplicationSyntax(
    IEnumerable<ImportSyntax> Imports,
    IEnumerable<ConceptSyntax> Concepts,
    IEnumerable<PolicySyntax> Policies,
    IEnumerable<ModuleSyntax> Modules,
    SourceLocation Location,
    DomainSyntax? Domain = null,
    IEnumerable<PersonaSyntax>? Personas = null,
    IEnumerable<SeedSyntax>? Seeds = null,
    AuthenticationSyntax? Authentication = null,
    IEnumerable<TypeSyntax>? Types = null,
    IEnumerable<UiProfileSyntax>? UiProfiles = null,
    IEnumerable<ThemeSyntax>? Themes = null,
    IEnumerable<TriggerSyntax>? Triggers = null,
    IEnumerable<LayoutSyntax>? Layouts = null) : SyntaxNode(Location), ISourceSyntax
{
    /// <summary>
    /// Gets the immutable numeric interpretation of this document.
    /// </summary>
    public SourceOptions SourceOptions { get; init; } = SourceOptions.Legacy;

    /// <summary>
    /// Gets the forms an earlier Screenplay version wrote in this document that sit in no layout, template, module or
    /// feature of their own - a renamed <c>outlet</c> line, for example. Kept for a migration.
    /// </summary>
    [SourceSpanMetadata]
    public IReadOnlyList<RetiredForm> RetiredForms { get; init; } = [];

    /// <summary>
    /// Gets the authoring-only metadata for additional caller details.
    /// </summary>
    public IdentitySyntax? Identity { get; init; }

    /// <summary>
    /// Gets the authoring-only <c>onboarding</c> block - how people sign up, are invited and accept terms.
    /// </summary>
    public OnboardingSyntax? Onboarding { get; init; }

    /// <summary>Gets the explicit agent operation allowlist; absence exposes nothing.</summary>
    public AgentsSyntax? Agents { get; init; }

    /// <summary>
    /// Gets the explicit reaction production mode, inherited by the composed application.
    /// Absence preserves legacy per-fact production.
    /// </summary>
    public ReactionProductionMode? ReactionProductionMode { get; init; }

    /// <summary>
    /// Gets the explicit command decision-read mode, inherited by the composed application.
    /// Absence preserves legacy command-read refusals.
    /// </summary>
    public CommandReadMode? CommandReadMode { get; init; }

    /// <summary>
    /// Gets the application <c>time zone</c> declaration (decisions 0106/0107); absence leaves the application calendar undeclared.
    /// </summary>
    public TimeZoneSyntax? TimeZone { get; init; }

    /// <summary>
    /// Gets the application <c>default locale</c> declaration (decision 0172); absence leaves the default to the host.
    /// </summary>
    public DefaultLocaleSyntax? DefaultLocale { get; init; }

    /// <summary>
    /// Gets the application's explicit realization profile marker, if one was declared.
    /// </summary>
    public PlatformSyntax? Platform { get; init; }

    /// <summary>
    /// Gets the application's named time-zone context members.
    /// </summary>
    public ApplicationContextSyntax? Context { get; init; }

    /// <summary>
    /// Gets the named behaviors the document declares, attached where a <c>uses</c> clause references them.
    /// </summary>
    public IEnumerable<BehaviorSyntax> Behaviors { get; init; } = [];

    /// <summary>
    /// Gets the <see cref="DesignSystemSyntax">design systems</see> the document declares; an application has at most one.
    /// </summary>
    public IEnumerable<DesignSystemSyntax> DesignSystems { get; init; } = [];

    /// <summary>
    /// Gets the sample data packs the document declares: design and preview time demo rows, never part of the executable model.
    /// </summary>
    public IEnumerable<SampleDataPackSyntax> SampleDataPacks { get; init; } = [];

    /// <summary>
    /// Gets what each layout or template exposes to whatever sits inside it.
    /// </summary>
    public IEnumerable<ExposureSyntax> Exposures { get; init; } = [];

    /// <summary>
    /// Gets the values each screen or nested template stores for what was exposed to it.
    /// </summary>
    public IEnumerable<InstanceContributionsSyntax> InstanceContributions { get; init; } = [];

    /// <summary>
    /// Gets the development and test users: people a session can act as, each playing zero or more personas. Authoring metadata, never part of the executable model.
    /// </summary>
    public IEnumerable<UserSyntax> Users { get; init; } = [];

    /// <summary>
    /// Gets the storylines: named, ordered paths through the model, such as user journeys. Authoring metadata, never part of the executable model.
    /// </summary>
    public IEnumerable<StorylineSyntax> Storylines { get; init; } = [];

    /// <summary>
    /// Gets the top-level <c>shape</c> declarations: the typed contracts of the data screens need.
    /// </summary>
    public IEnumerable<ShapeSyntax> Shapes { get; init; } = [];

    /// <summary>
    /// Gets the screens declared at the top level of the document, free of any slice. A slice adopts one with <c>uses screen</c>.
    /// </summary>
    public IEnumerable<ScreenSyntax> Screens { get; init; } = [];

    /// <summary>
    /// Gets the named sinks read models and graphs may choose with a <c>sink</c> directive. Realization metadata, never part
    /// of the executable model; a read model or graph that names no sink uses its kind's implicit default sink.
    /// </summary>
    public IEnumerable<SinkSyntax> Sinks { get; init; } = [];

    /// <summary>
    /// Gets the external services a sink may store read models in. Realization metadata, never part of the executable model.
    /// </summary>
    public IEnumerable<ServiceSyntax> Services { get; init; } = [];

    /// <summary>
    /// Gets the named secrets systems map settings from. Realization metadata, never part of the executable model: the
    /// model names a secret and a deployment binds the name to its store.
    /// </summary>
    public IEnumerable<SecretSyntax> Secrets { get; init; } = [];

    /// <summary>
    /// Gets the sticky notes placed on the personas canvas: authoring metadata around the personas, never part of the executable model.
    /// </summary>
    public IEnumerable<StickyNoteSyntax> StickyNotes { get; init; } = [];

    /// <summary>
    /// Gets the application-scoped specification examples.
    /// </summary>
    public IEnumerable<SpecificationExampleSyntax> Examples { get; init; } = [];

    /// <summary>
    /// Gets the application-scoped external systems.
    /// </summary>
    public IEnumerable<SystemSyntax> Systems { get; init; } = [];

    /// <summary>
    /// Gets the state machines the document declares: where a subject is in its lifecycle, derived from the read model they follow.
    /// </summary>
    public IEnumerable<StateMachineSyntax> StateMachines { get; init; } = [];

    /// <summary>
    /// Gets the workflows the document declares: durable graphs of actions, decisions, waits and approvals that run once per subject.
    /// </summary>
    public IEnumerable<WorkflowSyntax> Workflows { get; init; } = [];

    /// <summary>
    /// Gets the report-only processing purposes declared in the application.
    /// </summary>
    public IEnumerable<PurposeSyntax> Purposes { get; init; } = [];

    /// <summary>
    /// Gets the values this application adds to <c>$context</c> for everything beneath it.
    /// </summary>
    public IEnumerable<ProvideSyntax> Provides { get; init; } = [];

    /// <summary>
    /// Gets the <c>audience</c> declarations - the groups a tenant, user or system caller can be in at runtime.
    /// </summary>
    public IEnumerable<AudienceSyntax> Audiences { get; init; } = [];

    /// <summary>
    /// Gets the <c>availability</c> declarations - the reusable rules <c>available with</c> names.
    /// </summary>
    public IEnumerable<AvailabilitySyntax> Availabilities { get; init; } = [];

    /// <summary>
    /// Gets the <c>rehearsal</c> declarations - the stages inside the production deployment a caller can select, each with
    /// the audiences it grants and the parts it suspends.
    /// </summary>
    public IEnumerable<RehearsalSyntax> Rehearsals { get; init; } = [];

    /// <summary>
    /// Gets the <c>role</c> declarations - the roles the application owns, what each means and the roles it carries.
    /// </summary>
    public IEnumerable<RoleSyntax> Roles { get; init; } = [];

    /// <summary>Gets the group declarations owned by the application.</summary>
    public IEnumerable<GroupSyntax> Groups { get; init; } = [];

    /// <summary>Gets every physical application-owned event source declaration.</summary>
    public IEnumerable<EventSourceSyntax> EventSources { get; init; } = [];

    /// <summary>
    /// Gets the files the document imports at its top level - whole documents, merged into the application.
    /// </summary>
    public IEnumerable<FileImportSyntax> FileImports { get; init; } = [];

    /// <summary>
    /// Gets application-scoped template assignments inherited by modules, features and slices unless overridden.
    /// </summary>
    public IEnumerable<TemplateAssignmentSyntax> Templates { get; init; } = [];

    // Immutable parse-time host facts, not an executable typed trigger descriptor. Programmatic syntax
    // without a compiler context uses the language defaults; copying parsed syntax retains its context.
    internal IReadOnlyDictionary<string, TriggerDefinition>? RegisteredTriggers { get; init; }
}

/// <summary>
/// Represents an <c>import</c> of a construct from another module.
/// </summary>
/// <param name="QualifiedName">The fully qualified dotted name being imported.</param>
/// <param name="Location">The <see cref="SourceLocation"/> where the node starts in the source text.</param>
public record ImportSyntax(string QualifiedName, SourceLocation Location) : SyntaxNode(Location)
{
    /// <summary>
    /// Gets the visibility of the imported contract. An import with an origin is public.
    /// Ordinary imports retain their legacy private/local classification.
    /// </summary>
    public EventVisibility Visibility { get; init; } = EventVisibility.Private;

    /// <summary>
    /// Gets the opaque origin of the imported public event, not a filesystem path or a resolved name.
    /// </summary>
    public string? Origin { get; init; }

    /// <summary>
    /// Gets the short name - the last segment of the qualified name.
    /// </summary>
    public string Name => QualifiedName[(QualifiedName.LastIndexOf('.') + 1)..];
}
