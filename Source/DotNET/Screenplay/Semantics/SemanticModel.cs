// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Defines the portable slice kinds: state change and state view since ESM v1, automation and translate since ESM v6.
/// </summary>
public enum SemanticSliceKind
{
    /// <summary>
    /// An unknown kind. Unknown values are never admitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// A state-changing behavior.
    /// </summary>
    StateChange = 0,

    /// <summary>
    /// A state view behavior.
    /// </summary>
    StateView = 1,

    /// <summary>
    /// Behavior that runs when something happens, through reactions.
    /// </summary>
    Automation = 2,

    /// <summary>
    /// Outside data that becomes events, through captures and the reactions that translate them.
    /// </summary>
    Translate = 3
}

/// <summary>
/// Represents an ESM property.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Type">The resolved type.</param>
/// <param name="IsIdentifier">Whether the property supplies a modeled runtime identity.</param>
public sealed record SemanticProperty(SemanticId Id, string Name, SemanticTypeReference Type, bool IsIdentifier)
{
    /// <summary>
    /// Gets whether this command property is generated after request validation.
    /// </summary>
    public bool IsGenerated { get; init; }
}

/// <summary>
/// Represents a strongly typed primitive concept.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Primitive">The underlying primitive type.</param>
/// <param name="Values">The declared text enumeration values, in declaration order; non-empty only when <paramref name="Primitive"/> is text.</param>
/// <param name="Validations">The validation rules, in behavior order.</param>
public sealed record SemanticConcept(
    SemanticId Id,
    string Name,
    SemanticPrimitiveType Primitive,
    ImmutableArray<string> Values,
    ImmutableArray<SemanticValidationRule> Validations)
{
    /// <summary>
    /// Gets the non-positional int32 member identities, parallel to <see cref="Values"/>.
    /// Absence preserves legacy zero-based positional identity.
    /// </summary>
    public ImmutableArray<int>? Numbers { get; init; }

    /// <summary>
    /// Gets the value's compliance classification, when declared (ESM v13).
    /// </summary>
    public SemanticConceptCompliance? Compliance { get; init; }

    /// <summary>
    /// Gets the declared non-default value-generation strategy (ESM v15).
    /// </summary>
    public SemanticGeneration? Generation { get; init; }
}

/// <summary>
/// Represents a named composite value type.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Properties">The properties of the type.</param>
public sealed record SemanticCompositeType(SemanticId Id, string Name, ImmutableArray<SemanticProperty> Properties);

/// <summary>
/// Represents the immutable root application in ESM v1.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Concepts">The application concepts.</param>
/// <param name="Types">The application composite types.</param>
/// <param name="Modules">The application modules.</param>
public sealed record SemanticApplication(
    SemanticId Id,
    string Name,
    ImmutableArray<SemanticConcept> Concepts,
    ImmutableArray<SemanticCompositeType> Types,
    ImmutableArray<SemanticModule> Modules)
{
    /// <summary>Gets the named declarative policies of the application.</summary>
    public ImmutableArray<SemanticPolicy> Policies { get; init; } = [];

    /// <summary>Gets the audiences the application declares; empty for models before ESM v53.</summary>
    public ImmutableArray<SemanticAudience> Audiences { get; init; } = [];

    /// <summary>Gets the reusable availabilities the application declares; empty for models before ESM v53.</summary>
    public ImmutableArray<SemanticAvailability> Availabilities { get; init; } = [];

    /// <summary>Gets the rehearsals the application declares, with their availability presets; empty for models before ESM v74.</summary>
    public ImmutableArray<SemanticRehearsal> Rehearsals { get; init; } = [];

    /// <summary>Gets the roles the application declares, in declaration order; empty for models before ESM v78.</summary>
    public ImmutableArray<SemanticRole> Roles { get; init; } = [];

    /// <summary>Gets the identity detail contract, when the application declares one (ESM v81).</summary>
    public SemanticIdentity? Identity { get; init; }

    /// <summary>Gets the group declarations owned by the application.</summary>
    public ImmutableArray<SemanticGroup> Groups { get; init; } = [];

    /// <summary>
    /// Gets the values this application adds to the request context for everything beneath it. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticProvidedValue> Provides { get; init; } = [];

    /// <summary>
    /// Gets the application triggers the document declares; empty for models before ESM v6.
    /// </summary>
    public ImmutableArray<SemanticApplicationTrigger> Triggers { get; init; } = [];

    /// <summary>Gets the state machines the document declares; empty for models before ESM v36.</summary>
    public ImmutableArray<SemanticStateMachine> StateMachines { get; init; } = [];

    /// <summary>Gets the workflows the document declares; empty for models before ESM v36.</summary>
    public ImmutableArray<SemanticWorkflow> Workflows { get; init; } = [];

    /// <summary>
    /// Gets the property graphs of the application (ESM v38).
    /// </summary>
    public ImmutableArray<SemanticGraph> Graphs { get; init; } = [];

    /// <summary>
    /// Gets the projections that build the graphs (ESM v38).
    /// </summary>
    public ImmutableArray<SemanticGraphProjection> GraphProjections { get; init; } = [];

    /// <summary>
    /// Gets the specifications that assert the graphs (ESM v38).
    /// </summary>
    public ImmutableArray<SemanticGraphSpecification> GraphSpecifications { get; init; } = [];

    /// <summary>
    /// Gets the queries that read a graph (ESM v40).
    /// </summary>
    public ImmutableArray<SemanticGraphQuery> GraphQueries { get; init; } = [];

    /// <summary>
    /// Gets the screens declared free of any slice, which slices adopt (ESM v56).
    /// </summary>
    public ImmutableArray<SemanticScreen> Screens { get; init; } = [];

    /// <summary>
    /// Gets the declared event sources, or an empty collection for models without event routes.
    /// </summary>
    public ImmutableArray<SemanticEventSource> EventSources { get; init; } = [];

    /// <summary>
    /// Gets the explicit reaction production mode; absence retains legacy per-fact semantics.
    /// </summary>
    public SemanticReactionProductionMode? ReactionProductionMode { get; init; }

    /// <summary>
    /// Gets the explicit protected command reads mode; absence preserves legacy refusals.
    /// </summary>
    public SemanticCommandReadMode? CommandReadMode { get; init; }

    /// <summary>
    /// Gets the application time zone, or null when the model reads no clock. A clock model without a declared zone binds non-configurable UTC (ESM v37, decision 0106).
    /// </summary>
    public SemanticTimeZone? TimeZone { get; init; }

    /// <summary>Gets the external systems and the abilities they can be asked to perform (ESM v50, #1250), in declaration order.</summary>
    public ImmutableArray<SemanticSystem> Systems { get; init; } = [];

    /// <summary>Gets the explicit agent exposure allowlist (ESM v42), or null when absent.</summary>
    public SemanticAgents? Agents { get; init; }

    /// <summary>
    /// Gets the time-zone members the application declares in its <c>context</c> block, in declaration order (ESM v37, decision 0132).
    /// </summary>
    public ImmutableArray<string> ContextMembers { get; init; } = [];
}

/// <summary>
/// Represents a bounded semantic module.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Features">The module features.</param>
public sealed record SemanticModule(SemanticId Id, string Name, ImmutableArray<SemanticFeature> Features)
{
    /// <summary>
    /// Gets the availability gates of this module; every one has to hold for it to be there. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticAvailabilityRequirement> Available { get; init; } = [];

    /// <summary>
    /// Gets the values this module adds to the request context for everything beneath it. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticProvidedValue> Provides { get; init; } = [];
}

/// <summary>
/// Represents a semantic feature, optionally containing nested features.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Features">The nested features.</param>
/// <param name="Slices">The behavior slices.</param>
public sealed record SemanticFeature(
    SemanticId Id,
    string Name,
    ImmutableArray<SemanticFeature> Features,
    ImmutableArray<SemanticSlice> Slices)
{
    /// <summary>
    /// Gets the availability gates of this feature; every one has to hold for it to be there. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticAvailabilityRequirement> Available { get; init; } = [];

    /// <summary>
    /// Gets the values this feature adds to the request context for everything beneath it. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticProvidedValue> Provides { get; init; } = [];
}

/// <summary>
/// Represents the initial executable vertical slice.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Kind">The portable slice kind.</param>
/// <param name="Events">The event contracts.</param>
/// <param name="Commands">The commands.</param>
/// <param name="ReadModels">The read models.</param>
/// <param name="Projections">The projections.</param>
/// <param name="Queries">The keyed queries.</param>
/// <param name="Specifications">The executable baseline specifications.</param>
public sealed record SemanticSlice(
    SemanticId Id,
    string Name,
    SemanticSliceKind Kind,
    ImmutableArray<SemanticEventContract> Events,
    ImmutableArray<SemanticCommand> Commands,
    ImmutableArray<SemanticReadModel> ReadModels,
    ImmutableArray<SemanticProjection> Projections,
    ImmutableArray<SemanticKeyedQuery> Queries,
    ImmutableArray<SemanticSpecification> Specifications)
{
    /// <summary>
    /// Gets the append-time constraints the slice declares.
    /// </summary>
    public ImmutableArray<SemanticConstraint> Constraints { get; init; } = [];

    /// <summary>
    /// Gets the availability gates of this slice; every one has to hold for it to be there. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticAvailabilityRequirement> Available { get; init; } = [];

    /// <summary>
    /// Gets the values this slice adds to the request context for everything beneath it. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticProvidedValue> Provides { get; init; } = [];

    /// <summary>Gets opaque reducer contracts; empty for models without reducer bodies.</summary>
    public ImmutableArray<SemanticReducer> Reducers { get; init; } = [];

    /// <summary>
    /// Gets the reactions the slice declares; empty for models before ESM v6.
    /// </summary>
    public ImmutableArray<SemanticReaction> Reactions { get; init; } = [];

    /// <summary>
    /// Gets the captures the slice declares; empty for models before ESM v6.
    /// </summary>
    public ImmutableArray<SemanticCapture> Captures { get; init; } = [];

    /// <summary>
    /// Gets the explicitly declared direction of a translation; <see langword="null"/> for every other slice and for a
    /// translation that declares none, which keeps its historical inbound meaning.
    /// </summary>
    public SemanticTranslationDirection? Direction { get; init; }

    /// <summary>
    /// Gets the screens of the slice. Screens are admitted from ESM v42 when binding opts in to them.
    /// </summary>
    public ImmutableArray<SemanticScreen> Screens { get; init; } = [];

    /// <summary>
    /// Gets the free screens this slice adopts, with the data it provides to their needs (ESM v56).
    /// </summary>
    public ImmutableArray<SemanticScreenAdoption> Adoptions { get; init; } = [];

    /// <summary>
    /// Gets the queries a performer answers, listed so they have an operation identity (ESM v79). They are never executed.
    /// </summary>
    public ImmutableArray<SemanticPerformedQuery> PerformedQueries { get; init; } = [];
}
