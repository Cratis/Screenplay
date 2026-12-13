// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Screenplay.Semantics;

/// <summary>
/// Represents a declared rehearsal - a stage inside the production deployment that an authorized caller selects per
/// request - with the availability preset it applies on top of the production defaults. ESM v74.
/// </summary>
/// <remarks>
/// A rehearsal is a fourth grant level next to tenant, user and system: every caller in the rehearsal holds the audiences
/// it grants, and the parts it suspends are suspended for them. Production is the absence of a rehearsal. The
/// configuration values a rehearsal gives system settings are realization metadata carried by
/// <see cref="SemanticCompilation.SystemConfigurations"/>, not by the executable model.
/// </remarks>
/// <param name="Name">The rehearsal name, unique ignoring case; never <c>Production</c> or <c>Main</c>.</param>
/// <param name="Grants">The names of the audiences the rehearsal grants, in declaration order.</param>
/// <param name="Suspends">The <c>/</c>-separated paths of the modules, features and slices the rehearsal suspends, in declaration order.</param>
public sealed record SemanticRehearsal(string Name, ImmutableArray<string> Grants, ImmutableArray<string> Suspends)
{
    /// <summary>
    /// Gets the description shown to the people who switch to the rehearsal, or <see langword="null"/> when none is declared.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets the availability gates deciding who the rehearsal is there for, all of which have to hold. ESM v77.
    /// </summary>
    /// <remarks>
    /// The gates are decided against the caller's production grants - tenant, user and system, including named
    /// systems - never against the rehearsal's own preset or rehearsal-level grants, so a rehearsal cannot make itself
    /// available. Empty when the rehearsal declares no <c>available</c> gate.
    /// </remarks>
    public ImmutableArray<SemanticAvailabilityRequirement> Availability { get; init; } = [];

    /// <summary>
    /// Gets the name of the declared policy a caller has to satisfy to select the rehearsal, or <see langword="null"/>
    /// when none is declared. ESM v77.
    /// </summary>
    /// <remarks>
    /// With neither <see cref="Availability"/> nor a policy, nobody may select the rehearsal outside Development. With
    /// only one of them, that one decides, and an availability alone still requires an authenticated caller.
    /// </remarks>
    public string? Policy { get; init; }

    /// <summary>
    /// Gets who may override availability per request while in the rehearsal, or <see langword="null"/> when nobody may
    /// outside Development. ESM v77.
    /// </summary>
    public SemanticRehearsalOverrides? Overrides { get; init; }
}
