// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Names how an ability answers while a specification runs.
/// </summary>
public enum SemanticAbilityAnswerKind
{
    /// <summary>The ability returned values.</summary>
    Returned = 0,

    /// <summary>The ability answered with a declared outcome.</summary>
    Outcome = 1,

    /// <summary>The ability failed.</summary>
    Failed = 2,

    /// <summary>The live host will answer later; not valid as a specification answer.</summary>
    Pending = 3
}

/// <summary>
/// Represents event values in a semantic specification.
/// </summary>
/// <param name="EventContract">The event declaration semantic identity.</param>
/// <param name="Values">The event property values, canonically ordered by target identity.</param>
public sealed record SemanticSpecificationEvent(
    SemanticId EventContract,
    ImmutableArray<SemanticPropertyValue> Values)
{
    /// <summary>
    /// Gets the exact typed event source asserted for this occurrence; <see langword="null"/> is retained for semantic-v1 compatibility only.
    /// </summary>
    public SemanticEventSourceIdentity? EventSource { get; init; }

    /// <summary>
    /// Gets the explicit occurrence route, or null when no route is stated.
    /// </summary>
    public SemanticFixtureRoute? Route { get; init; }

    /// <summary>
    /// Gets whether a then-event explicitly requires an unrouted fact.
    /// </summary>
    public bool Unrouted { get; init; }

    /// <summary>
    /// Gets the exact ordered, duplicate-preserving tags a then-event requires on the appended fact; an empty array requires no tags and <see langword="null"/> leaves tags unchecked.
    /// </summary>
    public ImmutableArray<string>? ExpectedTags { get; init; }
}

/// <summary>
/// Represents the event occurrence appended by a semantic specification.
/// </summary>
/// <param name="EventContract">The event contract identity.</param>
/// <param name="Values">The concrete event payload.</param>
public sealed record SemanticSpecificationAppend(SemanticId EventContract, ImmutableArray<SemanticPropertyValue> Values)
{
    /// <summary>Gets the typed source for the occurrence, when explicitly asserted.</summary>
    public SemanticEventSourceIdentity? EventSource { get; init; }

    /// <summary>
    /// Gets the explicit route of the appended occurrence, or null for an unrouted append.
    /// </summary>
    public SemanticFixtureRoute? Route { get; init; }
}

/// <summary>
/// Represents the command exercised by a semantic specification.
/// </summary>
/// <param name="Command">The command semantic identity.</param>
/// <param name="Values">The command property values, canonically ordered by target identity.</param>
public sealed record SemanticSpecificationCommand(
    SemanticId Command,
    ImmutableArray<SemanticPropertyValue> Values)
{
    /// <summary>
    /// Gets generation fixtures, separate from request inputs; missing fixtures are permitted.
    /// </summary>
    public ImmutableArray<SemanticPropertyValue> GeneratedValues { get; init; } = [];

    /// <summary>
    /// Gets the exact typed state-change destination asserted for this command occurrence; <see langword="null"/> means no modeled default is applicable under legacy semantic-v1 behavior.
    /// </summary>
    public SemanticEventSourceIdentity? EventSource { get; init; }
}

/// <summary>
/// Represents one keyed read model state in a semantic specification.
/// </summary>
/// <param name="ReadModel">The read model semantic identity.</param>
/// <param name="Key">The runtime instance key.</param>
/// <param name="Values">The read model property values, canonically ordered by target identity.</param>
public sealed record SemanticSpecificationReadModel(
    SemanticId ReadModel,
    SemanticValue Key,
    ImmutableArray<SemanticPropertyValue> Values)
{
    /// <summary>Gets whether actual properties must exactly match the authored properties.</summary>
    public bool Exactly { get; init; }
}

/// <summary>Represents the absence of exactly one keyed read-model instance.</summary>
/// <param name="ReadModel">The read-model semantic identity.</param>
/// <param name="Key">The typed instance key.</param>
public sealed record SemanticSpecificationAbsentReadModel(SemanticId ReadModel, SemanticValue Key);

/// <summary>
/// Represents an expected keyed query result.
/// </summary>
/// <param name="Query">The query semantic identity.</param>
/// <param name="Key">The query key.</param>
/// <param name="Results">The expected results, matched without regard to order by unique read-model/key pairs.</param>
public sealed record SemanticSpecificationQueryResult(
    SemanticId Query,
    SemanticValue Key,
    ImmutableArray<SemanticSpecificationReadModel> Results)
{
    /// <summary>Gets whether every result row must have exactly the authored properties.</summary>
    public bool Exactly { get; init; }

    /// <summary>
    /// Gets supplied filter values in query declaration order.
    /// </summary>
    public ImmutableArray<SemanticQueryFilterValue> Filters { get; init; } = [];
}

/// <summary>
/// Represents a supplied query filter value.
/// </summary>
/// <param name="Filter">The filter argument identity.</param>
/// <param name="Value">The non-null scalar value.</param>
public sealed record SemanticQueryFilterValue(SemanticId Filter, SemanticValue Value);

/// <summary>
/// Represents an expected validation rejection.
/// </summary>
/// <param name="Code">The stable rejection code, or <see langword="null"/> when only rejection is asserted.</param>
/// <param name="Message">The expected message, or <see langword="null"/> when it is not asserted.</param>
/// <remarks>
/// A value beginning with <c>$strings.</c> is a string-key reference, never display text. The realization
/// resolves it against the active locale's paired <c>.strings</c> file (see internationalization.md).
/// </remarks>
public sealed record SemanticSpecificationError(string? Code, string? Message);

/// <summary>
/// Represents an executable baseline Given/When/Then specification.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="GivenEvents">The events establishing prior state, in occurrence order.</param>
/// <param name="GivenReadModels">The read model states establishing prior state, in authored order with unique read-model/key pairs.</param>
/// <param name="When">The command being exercised, or <see langword="null"/> for a read-only specification.</param>
/// <param name="ThenEvents">The expected events in authored append order.</param>
/// <param name="ThenReadModels">The expected read model states, in authored order with unique read-model/key pairs.</param>
/// <param name="ThenQueries">The expected keyed query results, in authored order with unique query/key pairs.</param>
/// <param name="ThenErrors">The expected validation rejections, in authored order.</param>
public sealed record SemanticSpecification(
    SemanticId Id,
    string Name,
    ImmutableArray<SemanticSpecificationEvent> GivenEvents,
    ImmutableArray<SemanticSpecificationReadModel> GivenReadModels,
    SemanticSpecificationCommand? When,
    ImmutableArray<SemanticSpecificationEvent> ThenEvents,
    ImmutableArray<SemanticSpecificationReadModel> ThenReadModels,
    ImmutableArray<SemanticSpecificationQueryResult> ThenQueries,
    ImmutableArray<SemanticSpecificationError> ThenErrors)
{
    /// <summary>Gets the explicit caller fixture, or null when no identity context was given.</summary>
    public SemanticCaller? GivenCaller { get; init; }

    /// <summary>Gets the explicit synthetic audit identity, independent of the authorization caller.</summary>
    public SemanticSpecificationIdentity? GivenIdentity { get; init; }

    /// <summary>
    /// Gets the response expectation, or null when no return assertion was authored.
    /// </summary>
    public SemanticSpecificationResponse? ThenReturns { get; init; }

    /// <summary>Gets whether an authorization denial, rather than a validation error, is asserted.</summary>
    public bool ThenDenied { get; init; }

    /// <summary>Gets the appended event action, mutually exclusive with <see cref="When"/>.</summary>
    public SemanticSpecificationAppend? WhenAppended { get; init; }

    /// <summary>
    /// Gets recovery delivery of an existing given fact to one reaction.
    /// </summary>
    public SemanticSpecificationRedelivery? WhenRedelivered { get; init; }

    /// <summary>
    /// Gets whether the action must append no new facts, excluding an append action's own fact.
    /// </summary>
    public bool ThenNoEvents { get; init; }

    /// <summary>Gets whether then-events are compared without regard to occurrence order.</summary>
    public bool ThenEventsInAnyOrder { get; init; }

    /// <summary>Gets the keyed read-model instances expected not to exist.</summary>
    public ImmutableArray<SemanticSpecificationAbsentReadModel> ThenAbsentReadModels { get; init; } = [];

    /// <summary>
    /// Gets the instant the scenario happens at, in round-trip UTC form; every occurrence in it takes this time.
    /// </summary>
    public string? GivenClock { get; init; }

    /// <summary>
    /// Gets the IANA time zone the scenario evaluates its calendar in, and the value of the <c>$context.timeZone</c> member (ESM v37).
    /// </summary>
    public string? GivenTimeZone { get; init; }

    /// <summary>
    /// Gets the records each capture saw last, per key, before the action.
    /// </summary>
    public ImmutableArray<SemanticSpecificationCapture> GivenCaptures { get; init; } = [];

    /// <summary>
    /// Gets the answers the invoked abilities give while the specification runs (ESM v51).
    /// </summary>
    public ImmutableArray<SemanticAbilityAnswer> GivenAbilityAnswers { get; init; } = [];

    /// <summary>
    /// Gets the values pinned for the generated properties of the commands that reactions invoke, in the order the invocations
    /// take them (ESM v30).
    /// </summary>
    public ImmutableArray<SemanticSpecificationGeneratedValue> GivenGenerated { get; init; } = [];

    /// <summary>
    /// Gets the instant the clock advances to, in round-trip UTC form, firing every clock trigger due on the way.
    /// </summary>
    public string? WhenClock { get; init; }

    /// <summary>
    /// Gets the trigger the specification fires.
    /// </summary>
    public SemanticSpecificationTrigger? WhenTrigger { get; init; }

    /// <summary>
    /// Gets the record the specification presents to a capture.
    /// </summary>
    public SemanticSpecificationCapture? WhenCapture { get; init; }

    /// <summary>
    /// Gets the invocations the specification's slice's reactions are expected to make, in invocation order (ESM v34).
    /// </summary>
    /// <remarks>
    /// When empty, invocations are not compared. When not empty, the recorded invocations must match in count and order -
    /// as a multiset under <see cref="ThenEventsInAnyOrder"/> - comparing only the stated values.
    /// </remarks>
    public ImmutableArray<SemanticSpecificationInvocation> ThenInvocations { get; init; } = [];
}

/// <summary>
/// Represents a trigger a specification fires.
/// </summary>
/// <param name="Kind">An application trigger, or the built-in startup or shutdown.</param>
/// <param name="Values">The values the occurrence carries.</param>
public sealed record SemanticSpecificationTrigger(SemanticReactionTriggerKind Kind, ImmutableArray<SemanticPropertyValue> Values)
{
    /// <summary>
    /// Gets the application trigger; unset for a built-in trigger.
    /// </summary>
    public SemanticId Trigger { get; init; }
}

/// <summary>
/// Represents a record presented to a capture in a specification.
/// </summary>
/// <param name="Capture">The capture semantic identity.</param>
/// <param name="Record">The source record.</param>
public sealed record SemanticSpecificationCapture(SemanticId Capture, SemanticCaptureRecord Record);

/// <summary>
/// Represents a value pinned for a generated property of a command a reaction invokes.
/// </summary>
/// <param name="Command">The invoked command.</param>
/// <param name="Property">The generated command property.</param>
/// <param name="Value">The pinned value; each invocation takes the next one pinned for its command and property.</param>
public sealed record SemanticSpecificationGeneratedValue(SemanticId Command, SemanticId Property, SemanticValue Value);

/// <summary>
/// Represents an invocation a specification expects its slice's reactions to make.
/// </summary>
/// <param name="Command">The invoked command.</param>
/// <param name="Values">The stated non-generated command property values, canonically ordered by target identity; unstated properties are not compared.</param>
public sealed record SemanticSpecificationInvocation(SemanticId Command, ImmutableArray<SemanticPropertyValue> Values)
{
    /// <summary>
    /// Gets the system whose ability is expected to be invoked, when the invocation targets an ability (ESM v51).
    /// </summary>
    public SemanticId System { get; init; }

    /// <summary>
    /// Gets the name of the ability expected to be invoked, or <c>null</c> when the invocation targets a command.
    /// </summary>
    public string? Ability { get; init; }

    /// <summary>
    /// Gets the stated ability input values, in the order they were stated; unstated inputs are not compared.
    /// </summary>
    public ImmutableArray<SemanticAbilityFieldValue> Inputs { get; init; } = [];
}

/// <summary>
/// A named value of an ability input or returned field.
/// </summary>
/// <param name="Name">The input or field name.</param>
/// <param name="Value">The value.</param>
public sealed record SemanticAbilityFieldValue(string Name, SemanticValue Value);

/// <summary>
/// The answer an ability gives while a specification runs (ESM v51).
/// </summary>
/// <param name="System">The system.</param>
/// <param name="Ability">The ability name.</param>
/// <param name="Kind">How the ability answers.</param>
public sealed record SemanticAbilityAnswer(SemanticId System, string Ability, SemanticAbilityAnswerKind Kind)
{
    /// <summary>
    /// Gets the declared outcome the ability answers with, for <see cref="SemanticAbilityAnswerKind.Outcome"/>.
    /// </summary>
    public string? Outcome { get; init; }

    /// <summary>
    /// Gets the failure reason, for <see cref="SemanticAbilityAnswerKind.Failed"/>.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// Gets the values the ability returns, for <see cref="SemanticAbilityAnswerKind.Returned"/>.
    /// </summary>
    public ImmutableArray<SemanticAbilityFieldValue> Values { get; init; } = [];
}
