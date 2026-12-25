// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Defines declarative validation behavior in ESM v1.
/// </summary>
/// <remarks>
/// Every rule except <see cref="NotEmpty"/> is satisfied by an absent value of an optional property -
/// presence is stated by <see cref="NotEmpty"/> alone. Text length counts UTF-16 code units of the
/// normalized text, the length .NET and JavaScript targets both report.
/// </remarks>
public enum SemanticValidationRuleKind
{
    /// <summary>
    /// An unknown rule. Unknown values are never admitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// The value must not be empty.
    /// </summary>
    NotEmpty = 0,

    /// <summary>
    /// The value must be no greater than the operand. The meaning follows the property type: a text value's
    /// length must be at most the whole-number operand, and a number must be at most the operand.
    /// </summary>
    Maximum = 1,

    /// <summary>
    /// The value must be no less than the operand. The meaning follows the property type: a text value's
    /// length must be at least the whole-number operand, and a number must be at least the operand.
    /// </summary>
    Minimum = 2,

    /// <summary>
    /// The value must equal the operand. Admitted for text, enumeration members, numbers and booleans.
    /// </summary>
    Equal = 3,

    /// <summary>
    /// The value must not equal the operand. Admitted for text, enumeration members, numbers and booleans.
    /// </summary>
    NotEqual = 4,

    /// <summary>
    /// The number must be greater than the operand.
    /// </summary>
    GreaterThan = 5,

    /// <summary>
    /// The number must be greater than or equal to the operand.
    /// </summary>
    GreaterThanOrEqual = 6,

    /// <summary>
    /// The number must be less than the operand.
    /// </summary>
    LessThan = 7,

    /// <summary>
    /// The number must be less than or equal to the operand.
    /// </summary>
    LessThanOrEqual = 8,

    /// <summary>
    /// The text length must equal the operand, which is a non-negative whole number rather than text.
    /// </summary>
    Length = 9,

    /// <summary>
    /// Every number in the collection must be greater than the operand. An empty collection satisfies it.
    /// </summary>
    AllGreaterThan = 10,

    /// <summary>
    /// Every number in the collection must be greater than or equal to the operand. An empty collection satisfies it.
    /// </summary>
    AllGreaterThanOrEqual = 11,

    /// <summary>
    /// A scalar text value must contain a match for the portable flagless JavaScript pattern in the text operand.
    /// Refused dialect constructs in older models block execution at plan time.
    /// </summary>
    Matches = 12,

    /// <summary>An opaque named or concept rule predicate; the reference evaluator cannot execute it.</summary>
    RulePredicate = 13,

    /// <summary>An opaque concept code validation block yielding zero or more rejection messages.</summary>
    CodeValidation = 14,

    /// <summary>
    /// A String concept must end in the exact check digits over its preceding ASCII digits.
    /// </summary>
    Checksum = 15,

    /// <summary>
    /// Scalar text must contain the literal operand using ordinal UTF-16 comparison.
    /// </summary>
    Contains = 16,

    /// <summary>
    /// Scalar text must not contain the literal operand using ordinal UTF-16 comparison.
    /// </summary>
    NotContains = 17,

    /// <summary>
    /// Scalar text must start with the literal operand using ordinal UTF-16 comparison.
    /// </summary>
    StartsWith = 18,

    /// <summary>
    /// Scalar text must end with the literal operand using ordinal UTF-16 comparison.
    /// </summary>
    EndsWith = 19,

    /// <summary>
    /// A decimal number must have at most the operand's number of decimal places. The operand is a non-negative whole number.
    /// </summary>
    DecimalPlaces = 20
}

/// <summary>
/// Defines how many read model instances an occurrence can affect.
/// </summary>
public enum AffectedInstanceCardinality
{
    /// <summary>
    /// An unknown cardinality. Unknown values are never admitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// Exactly one instance.
    /// </summary>
    One = 0,

    /// <summary>
    /// Zero or one instance.
    /// </summary>
    ZeroOrOne = 1,

    /// <summary>
    /// Zero or more instances.
    /// </summary>
    Many = 2
}

/// <summary>
/// Defines query result cardinality.
/// </summary>
public enum SemanticQueryCardinality
{
    /// <summary>
    /// An unknown cardinality. Unknown values are never admitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// Exactly one result.
    /// </summary>
    One = 0,

    /// <summary>
    /// Zero or one result.
    /// </summary>
    ZeroOrOne = 1,

    /// <summary>
    /// Zero or more results.
    /// </summary>
    Many = 2
}

/// <summary>
/// Defines query delivery behavior.
/// </summary>
public enum SemanticQueryDelivery
{
    /// <summary>
    /// An unknown delivery. Unknown values are never admitted.
    /// </summary>
    Unknown = -1,

    /// <summary>
    /// A deterministic snapshot.
    /// </summary>
    Snapshot = 0,

    /// <summary>
    /// A live result stream.
    /// </summary>
    Live = 1
}

/// <summary>
/// Represents a declarative validation rule or an opaque v3 validation attachment.
/// </summary>
/// <remarks>
/// Concept value rules are enforced on command input wherever the concept occurs, including collection elements
/// and values nested inside composites. They do not validate event payloads, read-model state or query keys.
/// </remarks>
/// <param name="Property">The property identity, or a default identity for a concept value rule.</param>
/// <param name="Kind">The rule kind.</param>
/// <param name="Operand">The optional concrete operand.</param>
/// <param name="Message">The optional rejection message.</param>
/// <remarks>
/// A value beginning with <c>$strings.</c> is a string-key reference, never display text. The realization
/// resolves it against the active locale's paired <c>.strings</c> file (see internationalization.md).
/// </remarks>
public sealed record SemanticValidationRule(
    SemanticId Property,
    SemanticValidationRuleKind Kind,
    SemanticValue? Operand,
    string? Message)
{
    /// <summary>The authored predicate name, when this is an opaque rule predicate.</summary>
    public string? Name { get; init; }

    /// <summary>The stable requirement identity for an opaque rule predicate.</summary>
    public string? RequirementId { get; init; }

    /// <summary>Gets the presentation severity; failures still reject at every level.</summary>
    public SemanticValidationSeverity Severity { get; init; } = SemanticValidationSeverity.Error;

    /// <summary>Gets the clock operand that replaces <see cref="Operand"/> (decision 0106), or null (ESM v37).</summary>
    public SemanticClockOperand? ClockOperand { get; init; }
}

/// <summary>
/// Represents a resolved property mapping.
/// </summary>
/// <param name="TargetProperty">The target property identity.</param>
/// <param name="Source">The source expression.</param>
public sealed record SemanticPropertyMapping(SemanticId TargetProperty, SemanticExpression Source);

/// <summary>
/// Represents a concrete property value.
/// </summary>
/// <param name="TargetProperty">The target property identity.</param>
/// <param name="Value">The concrete value.</param>
public sealed record SemanticPropertyValue(SemanticId TargetProperty, SemanticValue Value);

/// <summary>
/// Represents a persisted event contract; ESM v4 also carries its prior revisions.
/// </summary>
/// <param name="Id">The semantic identity of the declaration.</param>
/// <param name="ContractId">The stable persisted-fact identity.</param>
/// <param name="Revision">The immutable contract revision.</param>
/// <param name="Name">The current display name.</param>
/// <param name="Properties">The event properties.</param>
public sealed record SemanticEventContract(
    SemanticId Id,
    EventContractId ContractId,
    EventContractRevision Revision,
    string Name,
    ImmutableArray<SemanticProperty> Properties)
{
    /// <summary>
    /// Gets the pinned stored event type name, or null when it equals the display name.
    /// </summary>
    public string? StoredName { get; init; }

    /// <summary>
    /// Gets literal tags appended with every occurrence of this event.
    /// </summary>
    /// <remarks>
    /// Chronicle's IEventSequence.Append accepts tags and stores them as EventContext.Tags (Decision: 0001).
    /// </remarks>
    public ImmutableArray<string> Tags { get; init; } = [];

    /// <summary>The immediately preceding contract revision, if any.</summary>
    public EventContractRevision? Predecessor { get; init; }

    /// <summary>
    /// Gets whether the event is a public contract; private for every model before the version that admits public events.
    /// </summary>
    public SemanticEventVisibility Visibility { get; init; } = SemanticEventVisibility.Private;

    /// <summary>
    /// Gets the opaque store name a foreign public event comes from, or <see langword="null"/> for a local event.
    /// </summary>
    /// <remarks>The origin is never resolved; the shape is the one this model declares, and nothing verifies it against the producer.</remarks>
    public string? Origin { get; init; }

    /// <summary>Complete historical revisions, in ascending revision order.</summary>
    public ImmutableArray<SemanticEventRevision> PriorRevisions { get; init; } = [];

    /// <summary>Looks up a revision by contract identity and revision number.</summary>
    /// <param name="contractId"></param>
    /// <param name="revision"></param>
    public SemanticEventRevision? FindRevision(EventContractId contractId, EventContractRevision revision)
    {
        if (ContractId != contractId)
        {
            return null;
        }

        if (Revision == revision)
        {
            return new(Revision, Predecessor, Properties) { Tags = Tags };
        }

        return PriorRevisions.FirstOrDefault(value => value.Revision == revision);
    }
}

/// <summary>A complete historical event schema belonging to one contract.</summary>
/// <param name="Revision"></param>
/// <param name="Predecessor"></param>
/// <param name="Properties"></param>
public sealed record SemanticEventRevision(
    EventContractRevision Revision,
    EventContractRevision? Predecessor,
    ImmutableArray<SemanticProperty> Properties)
{
    /// <summary>Tags declared on this revision.</summary>
    public ImmutableArray<string> Tags { get; init; } = [];
}

/// <summary>
/// Represents one event a command or a reaction can produce.
/// </summary>
/// <param name="EventContract">The event declaration semantic identity.</param>
/// <param name="Condition">The optional production condition.</param>
/// <param name="Destination">The optional per-occurrence override of the command's default state-change destination.</param>
/// <param name="Mappings">The mappings in behavior order.</param>
public sealed record SemanticProducedEvent(
    SemanticId EventContract,
    SemanticExpression? Condition,
    SemanticExpression? Destination,
    ImmutableArray<SemanticPropertyMapping> Mappings)
{
    /// <summary>
    /// Gets the portable command-input condition. The legacy expression condition remains untouched.
    /// </summary>
    /// <remarks>
    /// Command-handler semantics have no Chronicle projection counterpart (Decision: 0001).
    /// </remarks>
    public SemanticCondition? When { get; init; }

    /// <summary>
    /// Gets literal tags appended only with this production.
    /// </summary>
    public ImmutableArray<string> Tags { get; init; } = [];

    /// <summary>
    /// Gets the type of the event source a reaction appends to; <c>null</c> for a command, whose destination is typed by the
    /// command, and for a reaction that appends to the event source of the event that set it off.
    /// </summary>
    public SemanticTypeReference? DestinationType { get; init; }

    /// <summary>
    /// Gets the complete route replacing the command route for this production.
    /// </summary>
    public SemanticCommandRoute? Route { get; init; }
}

/// <summary>
/// Represents the typed default state-change destination of a command.
/// </summary>
/// <param name="Type">The portable destination identity type.</param>
/// <param name="Value">The optional expression resolving the destination from command input; <see langword="null"/> requests one deterministic allocated identity.</param>
/// <remarks>
/// <paramref name="Type"/> must be a required scalar portable type. A non-null <paramref name="Value"/> must resolve from command input to exactly that type.
/// A produced event with no override uses this default; an override may target another required scalar type for explicit cross-stream production.
/// </remarks>
public sealed record SemanticStateChangeDestination(
    SemanticTypeReference Type,
    SemanticExpression? Value);

/// <summary>
/// Represents a portable command contract.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Properties">The command properties.</param>
/// <param name="Validations">The validation rules in behavior order.</param>
/// <param name="Produces">The produced events in behavior order.</param>
public sealed record SemanticCommand(
    SemanticId Id,
    string Name,
    ImmutableArray<SemanticProperty> Properties,
    ImmutableArray<SemanticValidationRule> Validations,
    ImmutableArray<SemanticProducedEvent> Produces)
{
    /// <summary>
    /// Gets the described handler contract, or null for a declarative command.
    /// </summary>
    public SemanticCommandHandler? Handler { get; init; }

    /// <summary>
    /// Gets the availability gates of this command; every one has to hold for it to be there. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticAvailabilityRequirement> Available { get; init; } = [];

    /// <summary>
    /// Gets the transient response contract, or null when the command has no response.
    /// </summary>
    public SemanticCommandResponse? Response { get; init; }

    /// <summary>
    /// Gets the required protected decision reads, in declaration order.
    /// </summary>
    public ImmutableArray<SemanticDecisionRead> Reads { get; init; } = [];

    /// <summary>
    /// Gets the route shared by the command's facts, or null for an unrouted command.
    /// </summary>
    public SemanticCommandRoute? Route { get; init; }

    /// <summary>Opaque whole-command code validation attachments in authored order; each yields zero or more rejection messages.</summary>
    public ImmutableArray<SemanticCodeValidation> CodeValidations { get; init; } = [];

    /// <summary>
    /// Gets the typed default event-source destination changed by this command.
    /// </summary>
    /// <remarks>
    /// This is an init-only property to preserve the public positional constructor and deconstruction shape.
    /// A produced event's own destination remains an optional per-occurrence override.
    /// </remarks>
    public SemanticStateChangeDestination? Destination { get; init; }

    /// <summary>
    /// Gets the command calendar, or null when the command declares none (ESM v37).
    /// </summary>
    public SemanticCommandCalendar? Calendar { get; init; }

    /// <summary>
    /// Gets command-wide requirements evaluated before any facts are produced.
    /// </summary>
    public ImmutableArray<SemanticRequirement> Requirements { get; init; } = [];

    /// <summary>Gets the effective authorization, or null for unrestricted commands.</summary>
    public SemanticAuthorization? Authorization { get; init; }
}

/// <summary>
/// Represents a keyed read model.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Properties">The read model properties.</param>
public sealed record SemanticReadModel(SemanticId Id, string Name, ImmutableArray<SemanticProperty> Properties)
{
    /// <summary>Gets the declared source and stream kind for a passive per-stream model.</summary>
    public SemanticObserverFilter? Stream { get; init; }

    /// <summary>
    /// Gets optional property identities in declaration order, when different from canonical identity order.
    /// This presentation metadata does not change key identity or execution.
    /// </summary>
    public ImmutableArray<SemanticId> PropertyOrder { get; init; } = [];
}

/// <summary>
/// Represents the deterministic identity of read model instances affected by a transition.
/// </summary>
/// <param name="Cardinality">The affected cardinality.</param>
/// <param name="Key">The expression producing the affected key or keys.</param>
public sealed record SemanticAffectedInstance(AffectedInstanceCardinality Cardinality, SemanticExpression Key);

/// <summary>
/// Represents one event-driven projection transition.
/// </summary>
/// <param name="EventContract">The event declaration semantic identity that causes the transition.</param>
/// <param name="AffectedInstance">The affected read model identity.</param>
/// <param name="Mappings">The state mappings in behavior order.</param>
public sealed record SemanticProjectionTransition(
    SemanticId EventContract,
    SemanticAffectedInstance AffectedInstance,
    ImmutableArray<SemanticPropertyMapping> Mappings);

/// <summary>
/// Represents a portable projection into one read model.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="ReadModel">The target read model identity.</param>
/// <param name="Transitions">The flat transitions in behavior order; empty when <see cref="Scope"/> carries the behavior.</param>
/// <remarks>
/// A projection has two shapes. The flat shape - <see cref="Transitions"/> with no <see cref="Scope"/> - is the original ESM v1
/// vertical: one transition per event, keyed by one event property, setting read-model properties directly. The scoped shape -
/// <see cref="Scope"/> with empty <see cref="Transitions"/> - carries everything Chronicle's projection definition can express:
/// children, nested objects, joins, removals, <c>every</c>/<c>all</c>, event-source and composite keys and every mapping kind.
/// A flat transition <c>(E, (One, event property k), [p := s])</c> is the scoped transition
/// <c>From(E, Value(EventProperty([k])), null, [Set([p], s)])</c>. The binder writes the flat shape whenever it can express the
/// projection, so existing consumers keep reading it unchanged, and the scoped shape otherwise.
/// </remarks>
public sealed record SemanticProjection(
    SemanticId Id,
    string Name,
    SemanticId ReadModel,
    ImmutableArray<SemanticProjectionTransition> Transitions)
{
    /// <summary>
    /// Gets the recursive projection behavior, or <see langword="null"/> for the flat shape.
    /// </summary>
    /// <remarks>
    /// This is an init-only property to preserve the public positional constructor and deconstruction shape.
    /// </remarks>
    public SemanticProjectionScope? Scope { get; init; }

    /// <summary>
    /// Gets what the projection builds. When <see cref="SemanticProjectionTargetKind.Event"/>, <see cref="ReadModel"/> holds
    /// the identity of the public event declaration that the folded state is published as.
    /// </summary>
    public SemanticProjectionTargetKind Target { get; init; } = SemanticProjectionTargetKind.ReadModel;
}

/// <summary>
/// Represents a deterministic read-model query.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The display name.</param>
/// <param name="Argument">The typed key argument, or <see langword="null"/> for an unkeyed list query.</param>
/// <param name="ReadModel">The queried read model identity.</param>
/// <param name="KeyProperty">The read model property matched by the key, or <see langword="null"/> for an unkeyed list query.</param>
/// <param name="Cardinality">The result cardinality.</param>
/// <param name="Delivery">The result delivery behavior.</param>
public sealed record SemanticKeyedQuery(
    SemanticId Id,
    string Name,
    SemanticReadModelQueryArgument? Argument,
    SemanticId ReadModel,
    SemanticId? KeyProperty,
    SemanticQueryCardinality Cardinality,
    SemanticQueryDelivery Delivery)
{
    /// <summary>Gets the effective authorization, or null for unrestricted queries.</summary>
    public SemanticAuthorization? Authorization { get; init; }

    /// <summary>
    /// Gets the availability gates of this query; every one has to hold for it to be there. ESM v53.
    /// </summary>
    public ImmutableArray<SemanticAvailabilityRequirement> Available { get; init; } = [];

    /// <summary>
    /// Gets caller-supplied equality filters in declaration order.
    /// </summary>
    public ImmutableArray<SemanticQueryFilter> Filters { get; init; } = [];

    /// <summary>
    /// Gets the caller-supplied parts of a single-instance key, replacing Argument and KeyProperty when present.
    /// </summary>
    public ImmutableArray<SemanticQueryKeyPart> KeyParts { get; init; } = [];

    /// <summary>
    /// Gets the policy that narrows the rows of a collection result (ESM v47), <see langword="null"/> when every row is returned.
    /// </summary>
    public SemanticPolicyReference? Narrowing { get; init; }

    /// <summary>Gets the optional server-computed row status (ESM v63).</summary>
    public SemanticQueryTone? Tones { get; init; }

    /// <summary>Gets the fixed predicate over result rows (ESM v71).</summary>
    public SemanticCondition? Where { get; init; }

    /// <summary>Gets the zone of the query's clock (ESM v72), using the same shape as a command calendar.</summary>
    public SemanticCommandCalendar? Calendar { get; init; }

    /// <summary>Gets the whole-day differences computed for each result row, in declaration order.</summary>
    public ImmutableArray<SemanticQueryComputedField> ComputedFields { get; init; } = [];
}

/// <summary>
/// Represents a typed keyed-query argument.
/// </summary>
/// <param name="Id">The stable semantic identity.</param>
/// <param name="Name">The argument name.</param>
/// <param name="Type">The argument type.</param>
public sealed record SemanticReadModelQueryArgument(SemanticId Id, string Name, SemanticTypeReference Type)
{
    /// <summary>Gets the authenticated caller value that supplies this part, or null for a request parameter.</summary>
    public SemanticQueryArgumentSource? Source { get; init; }
}

/// <summary>
/// Represents a caller-supplied filter on a collection query.
/// </summary>
/// <param name="Id">The stable argument identity.</param>
/// <param name="Name">The filter argument name.</param>
/// <param name="Type">The scalar type; optional means the caller may omit the filter.</param>
/// <param name="Property">The same-named read-model property identity for equality filters; unset for matching filters.</param>
public sealed record SemanticQueryFilter(SemanticId Id, string Name, SemanticTypeReference Type, SemanticId Property)
{
    /// <summary>
    /// Gets the optional text matching condition used instead of equality to <see cref="Property"/>.
    /// </summary>
    public SemanticCondition? Match { get; init; }
}
