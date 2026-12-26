// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics.Execution;

/// <summary>
/// Defines normalized portable execution outcomes.
/// </summary>
public enum SemanticExecutionOutcomeKind
{
    /// <summary>
    /// An unknown outcome. Unknown values are never emitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// The command and requested queries completed atomically.
    /// </summary>
    Accepted = 0,

    /// <summary>
    /// The command was rejected without changing the world.
    /// </summary>
    Rejected = 1,

    /// <summary>
    /// The decision must be reconsidered from fresh state.
    /// </summary>
    Conflict = 2,

    /// <summary>
    /// The plan or execution host lacks a required capability.
    /// </summary>
    Unsupported = 3
}

/// <summary>
/// Defines portable conflict categories.
/// </summary>
public enum SemanticConflictCategory
{
    /// <summary>
    /// An unknown conflict. Unknown values are never emitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// The decision state changed after it was read.
    /// </summary>
    DecisionStateChanged = 0
}

/// <summary>
/// Defines portable capabilities that can be unavailable at execution time.
/// </summary>
public enum SemanticExecutionCapability
{
    /// <summary>
    /// An unknown capability. Unknown values are never emitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// Command dispatch for the requested semantic identity.
    /// </summary>
    Command = 0,

    /// <summary>
    /// Query dispatch for the requested semantic identity.
    /// </summary>
    Query = 1,

    /// <summary>
    /// Deterministic allocation of a produced event destination.
    /// </summary>
    IdentityAllocation = 2,

    /// <summary>
    /// Projection of a complete keyed read-model state.
    /// </summary>
    Projection = 3,

    /// <summary>
    /// Specification dispatch for the requested semantic identity.
    /// </summary>
    Specification = 4,

    /// <summary>
    /// Authorization depends on a policy predicate that requires a target provider.
    /// </summary>
    Authorization = 5,

    /// <summary>
    /// A reaction: its body, or a cascade of reactions that does not settle.
    /// </summary>
    Reaction = 6,

    /// <summary>
    /// A described command reached its pending implementation body.
    /// </summary>
    ImplementationBody = 7
}

/// <summary>
/// Defines portable rejection categories.
/// </summary>
public enum SemanticRejectionCategory
{
    /// <summary>
    /// An unknown rejection. Unknown values are never emitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// The request does not match its command or query contract.
    /// </summary>
    Contract = 0,

    /// <summary>
    /// Declarative validation rejected the command or query.
    /// </summary>
    Validation = 1,

    /// <summary>
    /// An append-time constraint rejected the facts the command would append. The rejection code is the
    /// constraint name.
    /// </summary>
    Constraint = 2,

    /// <summary>The explicit caller does not satisfy authorization.</summary>
    Unauthorized = 3,

    /// <summary>
    /// A guarded generated event-source identity already has facts.
    /// </summary>
    Concurrency = 4
}

/// <summary>
/// Represents the audit identity recorded as having caused an event.
/// </summary>
/// <param name="Subject">The identity subject.</param>
/// <param name="Name">The identity name.</param>
/// <param name="UserName">The identity user name.</param>
public sealed record SemanticCausedBy(string Subject, string Name, string UserName);

/// <summary>
/// Represents one fact produced by portable execution.
/// </summary>
/// <param name="EventContract">The event declaration semantic identity.</param>
/// <param name="Destination">The modeled event-source destination.</param>
/// <param name="Values">The event values in target-property order.</param>
public sealed record SemanticFact(
    SemanticId EventContract,
    SemanticValue Destination,
    ImmutableArray<SemanticPropertyValue> Values)
{
    /// <summary>
    /// Gets the typed occurrence context; <see langword="null"/> is retained only for legacy semantic-v1 construction.
    /// </summary>
    /// <remarks>
    /// This is init-only to preserve the positional constructor and deconstruction shape during migration.
    /// When present, <see cref="SemanticEventContext.EventSource"/> must agree with <see cref="Destination"/>.
    /// </remarks>
    public SemanticEventContext? Context { get; init; }

    /// <summary>
    /// Gets append metadata from the event declaration followed by production-specific tags.
    /// </summary>
    public ImmutableArray<string> Tags { get; init; } = [];

    /// <summary>
    /// Gets the controlled occurrence time, when supplied by the execution host.
    /// </summary>
    public DateTimeOffset? Occurred { get; init; }

    /// <summary>
    /// Gets the audit identity recorded as having caused the event, when the execution host supplied one.
    /// <see langword="null"/> means the fact carries no caller identity (a given fixture, a reaction or an unauthenticated append).
    /// </summary>
    public SemanticCausedBy? CausedBy { get; init; }

    /// <summary>
    /// Gets the reaction that directly produced or invoked the command producing this fact.
    /// This causation identity is not a caller identity.
    /// </summary>
    public SemanticId? ReactionOrigin { get; init; }

    /// <summary>
    /// Gets the canonical stored route, or null for an unrouted fact.
    /// </summary>
    public SemanticEventRoute? Route { get; init; }
}

/// <summary>
/// Represents one keyed read-model instance in the portable world.
/// </summary>
/// <param name="ReadModel">The read-model semantic identity.</param>
/// <param name="Key">The modeled runtime key.</param>
/// <param name="Values">The current property values.</param>
public sealed record SemanticReadModelInstance(
    SemanticId ReadModel,
    SemanticValue Key,
    ImmutableArray<SemanticPropertyValue> Values);

/// <summary>
/// Represents one query requested after command execution.
/// </summary>
/// <param name="Query">The query semantic identity.</param>
/// <param name="Key">The query key.</param>
public sealed record SemanticQueryRequest(SemanticId Query, SemanticValue Key)
{
    /// <summary>
    /// Gets supplied equality filter values.
    /// </summary>
    public ImmutableArray<SemanticQueryFilterValue> Filters { get; init; } = [];

    // A clock fixture for row tones is not an occurrence observed by an authorization policy.
    internal DateTimeOffset? QueryClock { get; init; }
}

/// <summary>
/// Represents one normalized query result.
/// </summary>
/// <param name="Query">The query semantic identity.</param>
/// <param name="Key">The query key.</param>
/// <param name="Results">The results in deterministic comparison order.</param>
public sealed record SemanticQueryResult(
    SemanticId Query,
    SemanticValue Key,
    ImmutableArray<SemanticReadModelInstance> Results)
{
    /// <summary>
    /// Gets supplied filter values in query declaration order.
    /// </summary>
    public ImmutableArray<SemanticQueryFilterValue> Filters { get; init; } = [];
}

/// <summary>
/// Represents one command execution request.
/// </summary>
/// <param name="Command">The command semantic identity.</param>
/// <param name="Values">The command values.</param>
/// <param name="Queries">Queries to execute against tentative state after the command succeeds.</param>
/// <param name="AllocatedIdentities">Deterministic identities supplied for produced events without an explicit destination, keyed by command identity.</param>
public sealed record SemanticExecutionRequest(
    SemanticId Command,
    ImmutableArray<SemanticPropertyValue> Values,
    ImmutableArray<SemanticQueryRequest> Queries,
    ImmutableDictionary<SemanticId, SemanticValue> AllocatedIdentities)
{
    /// <summary>
    /// Gets deterministic fixtures for generated command properties, validated only when generation is reached.
    /// Default or empty means that no fixtures were supplied.
    /// </summary>
    public ImmutableArray<SemanticPropertyValue> GeneratedValues { get; init; } = [];

    /// <summary>
    /// Gets a value indicating that the request runs queries without a command.
    /// </summary>
    public bool IsReadOnly { get; init; }

    /// <summary>
    /// Gets the command occurrence context supplied by the caller for v2 execution.
    /// </summary>
    public SemanticCommandOccurrence? Occurrence { get; init; }

    /// <summary>
    /// Gets an explicit audit identity supplied independently of the clock and authorization caller.
    /// When absent, a timestamped occurrence can still supply the audit identity.
    /// </summary>
    public SemanticCausedBy? AuditIdentity { get; init; }

    /// <summary>
    /// Gets the IANA time zone the host supplies as <c>$context.timeZone</c> (the <c>TimeZone</c> runtime token), or null.
    /// </summary>
    public string? ContextTimeZone { get; init; }

    /// <summary>
    /// Gets the IANA time zones the host supplies for the declared application context members, keyed by member name (decision 0132).
    /// A command whose calendar reads a declared member fails when its entry is missing, empty or not an IANA id; there is no fallback.
    /// </summary>
    public ImmutableDictionary<string, string> ContextTimeZones { get; init; } = ImmutableDictionary<string, string>.Empty.WithComparers(StringComparer.Ordinal);

    /// <summary>
    /// Gets the time zone the deployment configures, applied only when the application time zone is declared configurable, or null.
    /// </summary>
    public string? ConfiguredTimeZone { get; init; }

    /// <summary>
    /// Gets the IANA time zone a specification pins with <c>given time zone</c>, or null; it replaces the application zone, and a command calendar still wins. Candidate-only.
    /// </summary>
    public string? ScenarioTimeZone { get; init; }

    /// <summary>Gets the tenant supplied to host-owned rule execution, if known.</summary>
    public string? Tenant { get; init; }

    /// <summary>
    /// Gets the typed identity of a caller-allocated event source.
    /// </summary>
    public SemanticTypeReference? AllocatedEventSourceType { get; init; }

    /// <summary>Gets the explicitly supplied caller; null means no identity context was provided.</summary>
    public SemanticCaller? Caller { get; init; }

    /// <summary>
    /// Gets the identity details the host resolved for this authenticated caller and request, keyed by detail name.
    /// An entry of <see cref="SemanticValue.Null"/> means the detail is absent; an omitted entry uses normal resolution.
    /// A query-sourced detail holds its whole row as a <see cref="SemanticCompositeValue"/> keyed by read-model property.
    /// The evaluator checks only that the row is a composite value holding the mapped member at most once; it refuses the
    /// command otherwise. A row that lacks a required member, or uses the wrong
    /// property ids, counts as if the member were absent, so an optional event property is left out and a required one is refused.
    /// </summary>
    public ImmutableDictionary<string, SemanticValue>? IdentityDetails { get; init; }

    /// <summary>
    /// Gets the reaction invoking this command, independently of caller authorization and audit identity.
    /// </summary>
    public SemanticId? ReactionOrigin { get; init; }

    internal SemanticCausedBy? EffectiveAuditIdentity => AuditIdentity ?? (Occurrence is { IsTimeOnly: false } occurrence ? occurrence.CausedBy : null);

    internal SemanticReactionIdentity? RunsAs { get; init; }

    internal bool CollectRefusalDetails { get; init; }

    /// <summary>
    /// Creates a request that only queries established world state.
    /// </summary>
    /// <param name="queries">Queries to execute.</param>
    /// <returns>The read-only request.</returns>
    public static SemanticExecutionRequest ForQueries(ImmutableArray<SemanticQueryRequest> queries) =>
        new(default, [], queries, EmptyAllocatedIdentities()) { IsReadOnly = true };

    /// <summary>
    /// Creates a request with no generated identity requirements.
    /// </summary>
    /// <param name="command">The command semantic identity.</param>
    /// <param name="values">The command values.</param>
    /// <param name="queries">Queries to execute after success.</param>
    /// <returns>The request.</returns>
    public static SemanticExecutionRequest Create(
        SemanticId command,
        ImmutableArray<SemanticPropertyValue> values,
        ImmutableArray<SemanticQueryRequest> queries) =>
        new(command, values, queries, EmptyAllocatedIdentities());

    static ImmutableDictionary<SemanticId, SemanticValue> EmptyAllocatedIdentities() =>
        ImmutableDictionary<SemanticId, SemanticValue>.Empty.WithComparers(EqualityComparer<SemanticId>.Default);
}

/// <summary>
/// Represents the base of every normalized execution result.
/// </summary>
/// <param name="Kind">The outcome kind.</param>
/// <param name="World">
/// The resulting world. A failed command leaves its input world unchanged; a failed v6 cascade retains facts
/// accepted before the failure. <see cref="SemanticReactionSettlement"/> returns the input world instead.
/// </param>
public abstract record SemanticExecutionResult(SemanticExecutionOutcomeKind Kind, SemanticWorld World)
{
    /// <summary>Gets the payload members associated with a type mismatch, if any.</summary>
    public ImmutableArray<string> Members { get; init; } = [];
}

/// <summary>
/// Represents an accepted atomic execution.
/// </summary>
/// <param name="World">The resulting committed world.</param>
/// <param name="Facts">The facts produced by this execution.</param>
/// <param name="Queries">The requested query results against tentative committed state.</param>
public sealed record SemanticAccepted(
    SemanticWorld World,
    ImmutableArray<SemanticFact> Facts,
    ImmutableArray<SemanticQueryResult> Queries) : SemanticExecutionResult(SemanticExecutionOutcomeKind.Accepted, World)
{
    /// <summary>
    /// Gets the initiating command's response; null means no response, not a semantic null response.
    /// World establishment and read-only execution have no command response.
    /// </summary>
    public SemanticExecutionResponse? Response { get; init; }

    /// <summary>
    /// Gets the ability invocations the host must persist with the accepted batch and answer later.
    /// </summary>
    public ImmutableArray<SemanticPendingAbilityInvocation> PendingInvocations { get; init; } = [];
}

/// <summary>
/// Describes one failed validation rule or requirement, including its presentation severity.
/// </summary>
/// <param name="Message">The authored or generated message.</param>
/// <param name="Severity">The presentation severity; every level still rejects.</param>
public sealed record SemanticValidationFailure(string Message, SemanticValidationSeverity Severity)
{
    /// <summary>Gets the affected payload members, if any.</summary>
    public ImmutableArray<string> Members { get; init; } = [];
}

/// <summary>
/// Represents a rejected command.
/// </summary>
/// <param name="World">The unchanged world.</param>
/// <param name="Category">The rejection category.</param>
/// <param name="Code">The optional stable rejection code.</param>
/// <param name="Details">Rejection details, or a symbolic string key when <see cref="MessageIsStringKey"/> is true.</param>
public sealed record SemanticRejected(
    SemanticWorld World,
    SemanticRejectionCategory Category,
    string? Code,
    string Details) : SemanticExecutionResult(SemanticExecutionOutcomeKind.Rejected, World)
{
    /// <summary>
    /// Gets whether <see cref="Details"/> is a string key rather than text for display.
    /// </summary>
    /// <remarks>
    /// A key beginning with <c>$strings.</c> must be resolved by the realization against the active
    /// locale's paired <c>.strings</c> file (see internationalization.md); it is never display text.
    /// </remarks>
    public bool MessageIsStringKey { get; init; }

    /// <summary>Gets all failed validation rules and requirements in evaluation order.</summary>
    public ImmutableArray<SemanticValidationFailure> ValidationFailures { get; init; } = [];

    /// <summary>
    /// Gets constraint failures in result order for an invocation with refusal handling.
    /// </summary>
    public ImmutableArray<SemanticConstraintFailure> ConstraintFailures { get; init; } = [];

    /// <summary>
    /// Gets the first violating atomic reaction production, when rejection arose in a batch.
    /// </summary>
    public SemanticProductionLocator? Production { get; init; }
}

/// <summary>
/// Represents a decision conflict requiring reconsideration.
/// </summary>
/// <param name="World">The unchanged world.</param>
/// <param name="Category">The stable conflict category.</param>
/// <param name="Details">Human-readable conflict details.</param>
public sealed record SemanticConflict(
    SemanticWorld World,
    SemanticConflictCategory Category,
    string Details) : SemanticExecutionResult(SemanticExecutionOutcomeKind.Conflict, World);

/// <summary>
/// Represents a missing execution capability.
/// </summary>
/// <param name="World">The unchanged world.</param>
/// <param name="Capability">The missing capability.</param>
/// <param name="Details">Human-readable capability details.</param>
public sealed record SemanticUnsupported(
    SemanticWorld World,
    SemanticExecutionCapability Capability,
    string Details) : SemanticExecutionResult(SemanticExecutionOutcomeKind.Unsupported, World);
