// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents who may override availability per request inside a rehearsal, and how far. ESM v77.
/// </summary>
/// <remarks>
/// Production always runs as declared: availability overrides outside Development exist only inside a rehearsal that
/// declares them. Suspensions are never overridable.
/// </remarks>
/// <param name="Permission">The <see cref="SemanticAvailabilityOverridePermission">permission</see> granted.</param>
/// <param name="Availability">The availability gates, decided against production grants, a caller has to hold.</param>
public sealed record SemanticRehearsalOverrides(SemanticAvailabilityOverridePermission Permission, ImmutableArray<SemanticAvailabilityRequirement> Availability)
{
    /// <summary>
    /// Gets the name of the declared policy a caller has to satisfy as well, or <see langword="null"/> when none is declared.
    /// </summary>
    public string? Policy { get; init; }
}
