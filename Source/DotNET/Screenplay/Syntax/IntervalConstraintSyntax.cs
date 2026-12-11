// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Screenplay.Syntax;

/// <summary>Represents a <c>no overlap</c> rule for an event's interval.</summary>
/// <param name="Name">The constraint name.</param>
/// <param name="Start">The start property.</param>
/// <param name="Event">The event which holds the interval.</param>
/// <param name="Location">The source location of the rule.</param>
public record IntervalConstraintSyntax(string Name, string Start, string Event, SourceLocation Location) : ConstraintSyntax(Name, Location)
{
    /// <summary>Gets the end property of an <c>until</c> rule.</summary>
    public string? End { get; init; }

    /// <summary>Gets the literal length of a <c>for</c> rule, when declared.</summary>
    public int? LengthAmount { get; init; }

    /// <summary>Gets the length property of a <c>for</c> rule, when declared.</summary>
    public string? LengthProperty { get; init; }

    /// <summary>Gets the unit of the interval length as written.</summary>
    public string? LengthUnit { get; init; }

    /// <summary>Gets the scope key properties in declared order.</summary>
    public IEnumerable<string> Scope { get; init; } = [];

    internal IEnumerable<string> Properties => new[] { Start, End, LengthProperty }.OfType<string>().Concat(Scope).Distinct(StringComparer.Ordinal);
}

/// <summary>Represents an authored, positive interval buffer.</summary>
/// <param name="Amount">The amount of clearance.</param>
/// <param name="Unit">The unit of clearance as written.</param>
public sealed record IntervalBuffer(int Amount, string Unit);
