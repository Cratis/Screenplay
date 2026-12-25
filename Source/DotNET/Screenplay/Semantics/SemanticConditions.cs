// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Defines comparison operators.
/// </summary>
public enum SemanticComparisonOperator
{
    /// <summary>
    /// Equality.
    /// </summary>
    Equal,

    /// <summary>
    /// Inequality.
    /// </summary>
    NotEqual,

    /// <summary>
    /// Greater than.
    /// </summary>
    GreaterThan,

    /// <summary>
    /// Greater than or equal.
    /// </summary>
    GreaterThanOrEqual,

    /// <summary>
    /// Less than.
    /// </summary>
    LessThan,

    /// <summary>
    /// Less than or equal.
    /// </summary>
    LessThanOrEqual,

    /// <summary>
    /// Text contains a substring, or a collection holds an element (ESM v45, policy state conditions).
    /// </summary>
    Contains,

    /// <summary>
    /// Text starts with a prefix (ESM v45, policy state conditions).
    /// </summary>
    StartsWith
}

/// <summary>
/// Defines logical operators.
/// </summary>
public enum SemanticLogicalOperator
{
    /// <summary>
    /// Conjunction.
    /// </summary>
    And,

    /// <summary>
    /// Disjunction.
    /// </summary>
    Or
}

/// <summary>
/// A portable Boolean condition evaluated against command input and admitted protected reads.
/// </summary>
public abstract record SemanticCondition;

/// <summary>
/// A comparison of two typed operands.
/// </summary>
/// <param name="Left">The left operand.</param>
/// <param name="Operator">The comparison.</param>
/// <param name="Right">The right operand.</param>
public sealed record SemanticComparison(SemanticConditionOperand Left, SemanticComparisonOperator Operator, SemanticConditionOperand Right) : SemanticCondition;

/// <summary>
/// A logical combination of two conditions; tree shape preserves grouping and precedence.
/// </summary>
/// <param name="Left">The left condition.</param>
/// <param name="Operator">The logical operator.</param>
/// <param name="Right">The right condition.</param>
public sealed record SemanticLogicalCondition(SemanticCondition Left, SemanticLogicalOperator Operator, SemanticCondition Right) : SemanticCondition;

/// <summary>
/// An operand referencing a command or protected view property, or a constant (exactly one is set).
/// </summary>
/// <param name="Property">The command or view property identity, or default for a constant.</param>
/// <param name="Value">The constant, or null for a property reference.</param>
public sealed record SemanticConditionOperand(SemanticId Property, SemanticValue? Value)
{
    /// <summary>Gets the ordered signed terms, only for arithmetic on the left of a comparison (ESM v70).</summary>
    public ImmutableArray<SemanticArithmeticTerm> Arithmetic { get; init; }

    /// <summary>
    /// Gets the protected read name when the property belongs to its view rather than the command.
    /// </summary>
    public string? Read { get; init; }

    /// <summary>
    /// Gets the clock operand (decision 0106) when this operand is <c>today</c>, <c>now</c> or an offset of them; the property and constant are then unset.
    /// </summary>
    public SemanticClockOperand? Clock { get; init; }

    /// <summary>
    /// Gets a value indicating that the operand is the <c>Date</c> of the referenced <see cref="Property"/> (<c>date of createdAt</c>).
    /// </summary>
    public bool DateOf { get; init; }

    /// <summary>
    /// Gets whether the operand is the caller's identifier - <c>$identity.id</c> - which a policy state condition compares a read property with (ESM v48).
    /// </summary>
    public bool CallerId { get; init; }

    /// <summary>
    /// Gets whether the operand is the caller's user name - <c>$identity.userName</c> - which a policy state condition compares a read property with (ESM v87).
    /// </summary>
    public bool CallerUserName { get; init; }

    /// <summary>Gets the direct member of each collection element in a query membership test (ESM v67).</summary>
    public SemanticId? Member { get; init; }
}

/// <summary>
/// A command-wide guard and its rejection message.
/// </summary>
/// <param name="Condition">The guard.</param>
/// <param name="Message">The rejection message.</param>
/// <remarks>
/// A value beginning with <c>$strings.</c> is a string-key reference, never display text. The realization
/// resolves it against the active locale's paired <c>.strings</c> file (see internationalization.md).
/// </remarks>
public sealed record SemanticRequirement(SemanticCondition Condition, string? Message)
{
    /// <summary>
    /// The rejection message used when no message is authored.
    /// </summary>
    public const string DefaultMessage = "Command requirement was not met.";

    /// <summary>Gets the presentation severity; failures still reject at every level.</summary>
    public SemanticValidationSeverity Severity { get; init; } = SemanticValidationSeverity.Error;
}
